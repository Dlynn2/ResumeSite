namespace ResumeSite.Server.DTO
{
    public class ApodDto
    {
        public string Copyright { get; set; }

        public string Title { get; set; }

        public DateTime Date { get; set; }

        public string Explanation { get; set; }

        public string url { get; set; }

        public string? media_type { get; set; }

        public string? hdurl { get; set; }

        public string? alt { get; set; }
    }
}
