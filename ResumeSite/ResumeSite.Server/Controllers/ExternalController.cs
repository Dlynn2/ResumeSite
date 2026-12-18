using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ResumeSite.Server.Data;
using ResumeSite.Server.Data.Models;
using ResumeSite.Server.DTO;
using ResumeSite.Server.DTO.ResumeSite.Server.DTO;
using System.Globalization;
using UAParser;

namespace ResumeSite.Server.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class ExternalController : Controller
    {
        private readonly ILogger<ExternalController> _logger;

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ResumeDbContext _dbContext;
        public ExternalController(ILogger<ExternalController> logger,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            IConfiguration configuration,
            ResumeDbContext context)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _httpClient = _httpClientFactory.CreateClient();
            _configuration = configuration;
            _dbContext = context;
        }

        [HttpGet]
        public async Task<ActionResult<ApodDto>> Get(DateTime apodDate, CancellationToken cancellationToken)
        {
            string cacheKey = $"apod_{apodDate:yyyyMMdd}";
            if (_cache.TryGetValue(cacheKey, out ApodDto cachedApod))
            {
                return cachedApod;
            }
            string date = apodDate.ToString("yyMMdd", CultureInfo.InvariantCulture);
            string url = $"https://science.nasa.gov/wp-json/wp/v2/apod-basic/?date_from={date}&date_to={date}&per_page=1";
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("NASA APOD request for {ApodDate} failed with status {StatusCode}", apodDate, response.StatusCode);
                return Problem(statusCode: StatusCodes.Status502BadGateway, title: "NASA APOD is unavailable");
            }

            ApodDto apodDtoResponse;
            try
            {
                var json = JToken.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                var entries = json.Type switch
                {
                    JTokenType.Array => json.ToObject<List<ApodDto?>>(),
                    JTokenType.Object => new List<ApodDto?> { json.ToObject<ApodDto>() },
                    _ => null
                };
                var matches = entries?.OfType<ApodDto>().Where(entry => entry.Date.Date == apodDate.Date).ToList();
                if (matches == null || matches.Count != 1)
                {
                    _logger.LogWarning("NASA APOD returned an unexpected number of entries for {ApodDate}", apodDate);
                    return Problem(statusCode: StatusCodes.Status502BadGateway, title: "NASA APOD returned an unexpected response");
                }
                apodDtoResponse = matches[0];
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "NASA APOD returned invalid JSON for {ApodDate}", apodDate);
                return Problem(statusCode: StatusCodes.Status502BadGateway, title: "NASA APOD returned an invalid response");
            }

            var midnight = DateTime.Now.Date.AddDays(1);
            var cacheEntryOptions = new MemoryCacheEntryOptions { AbsoluteExpiration = midnight };
            _cache.Set(cacheKey, apodDtoResponse, cacheEntryOptions);
            return apodDtoResponse;
        }

        [HttpGet]
        [Route("IpInfo")]
        public async Task<IActionResult> GetIpInfo(CancellationToken cancellationToken)
        {
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (string.IsNullOrWhiteSpace(ip))
                return BadRequest("Unable to determine IP address.");

            var rateLimitKey = $"ip-info:{ip}";
            if (_cache.TryGetValue(rateLimitKey, out _))
                return StatusCode(StatusCodes.Status429TooManyRequests, "Analytics update is rate limited.");
            _cache.Set(rateLimitKey, true, TimeSpan.FromMinutes(15));

            var ipInfoTask = GetIpInfoInternal(ip, cancellationToken);
            var weatherInfoTask = GetWeatherInfoInternal(ip, cancellationToken);

            await Task.WhenAll(ipInfoTask, weatherInfoTask);

            var ipInfo = await ipInfoTask;
            var weatherInfo = await weatherInfoTask;
            var userAgentString = Request.Headers["User-Agent"].ToString();
            var uaParser = Parser.GetDefault();
            ClientInfo clientInfo = uaParser.Parse(userAgentString);

            UserInfo userInfo = new UserInfo
            {
                IpAddress = ip,
                CityName = ipInfo?.City,
                CountryName = ipInfo?.Country_Name,
                Weather = weatherInfo?.Current?.Temperature.ToString() ?? "N/A",
                VistedAt = DateTime.UtcNow,
                HostName = ipInfo?.Hostname ?? "N/A",
                UserAgent = Request.Headers["User-Agent"].ToString() ?? "N/A",
                Browser = $"{clientInfo.UA.Family} {clientInfo.UA.Major}",
                OperatingSystem = $"{clientInfo.OS.Family} {clientInfo.OS.Major}",
                DeviceType = clientInfo.Device.Family,
                RegionName = ipInfo?.Region_Name ?? "N/A"
            };
            _dbContext.Add(userInfo);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving user info to database.");
            }
            _cache.Remove("analytics");
            return Ok(new { IpInfo = ipInfo, WeatherInfo = weatherInfo });
        }

        private async Task<IpInfoDto?> GetIpInfoInternal(string ip, CancellationToken cancellationToken)
        {
            string? apiKey = _configuration.GetValue<string>(Constants.IpStackKey);
            string url = $"https://api.ipstack.com/{Uri.EscapeDataString(ip)}?access_key={Uri.EscapeDataString(apiKey ?? string.Empty)}";

            var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, url);
            var response = await _httpClient.SendAsync(httpRequestMessage, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                return JsonConvert.DeserializeObject<IpInfoDto>(json);
            }
            return null;
        }

        private async Task<WeatherInfoDto?> GetWeatherInfoInternal(string ip, CancellationToken cancellationToken)
        {
            string? apiKey = _configuration.GetValue<string>(Constants.WeatherStackKey);
            string url = $"https://api.weatherstack.com/current?access_key={Uri.EscapeDataString(apiKey ?? string.Empty)}&query={Uri.EscapeDataString(ip)}&units=f";

            var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, url);
            var response = await _httpClient.SendAsync(httpRequestMessage, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                return JsonConvert.DeserializeObject<WeatherInfoDto>(json);
            }
            return null;
        }

        
        public class SpotifyAuthRequest
        {
            public string Code { get; set; }
        }
    }
}
