import { PieChart } from '@mui/x-charts/PieChart';
import { useDrawingArea } from '@mui/x-charts/hooks';
import { styled } from '@mui/material/styles';
import Typography from '@mui/material/Typography';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import Box from '@mui/material/Box';
import Stack from '@mui/material/Stack';
import LinearProgress, { linearProgressClasses } from '@mui/material/LinearProgress';

export interface ChartDataItem {
  label: string;
  value: number;
}

interface AnalyticsPieChartProps {
  data: ChartDataItem[];
  title?: string;
}

const StyledText = styled('text', {
  shouldForwardProp: (prop) => prop !== 'variant',
})<{ variant: 'primary' | 'secondary' }>(({ theme }) => ({
  textAnchor: 'middle',
  dominantBaseline: 'central',
  fill: (theme.vars || theme).palette.text.secondary,
  fontSize: theme.typography.body2.fontSize,
  fontWeight: theme.typography.body2.fontWeight,
}));

function PieCenterLabel({
  primaryText,
  secondaryText,
}: {
  primaryText: string;
  secondaryText: string;
}) {
  const { width, height, left, top } = useDrawingArea();
  const primaryY = top + height / 2 - 10;
  const secondaryY = primaryY + 24;

  return (
    <>
      <StyledText variant="primary" x={left + width / 2} y={primaryY}>
        {primaryText}
      </StyledText>
      <StyledText variant="secondary" x={left + width / 2} y={secondaryY}>
        {secondaryText}
      </StyledText>
    </>
  );
}

const colors = [
  'hsl(220, 20%, 65%)',
  'hsl(220, 20%, 42%)',
  'hsl(220, 20%, 35%)',
  'hsl(220, 20%, 25%)',
  // add more if needed
];

export default function AnalyticsPieChart({
  data,
  title = 'Users by category',
}: AnalyticsPieChartProps) {
  const total = data.reduce((sum, d) => sum + d.value, 0);

  return (
    <Card
      variant="outlined"
      sx={{
        display: 'flex',
        flexDirection: 'column',
        width: '100%',
        height: { xs: 400, md: 420, lg: 440 },
        overflow: 'hidden',
      }}
    >
      <CardContent
        sx={{
          height: '100%',
          boxSizing: 'border-box',
          overflow: 'hidden',
          p: { xs: 2, sm: 2.5 },
          '&:last-child': { pb: { xs: 2, sm: 2.5 } },
        }}
      >
        <Typography component="h2" variant="subtitle2">
          {title}
        </Typography>
        <Box
          sx={{
            display: 'flex',
            justifyContent: 'center',
            alignItems: 'center',
            height: { xs: 190, lg: 210 },
          }}
        >
          <PieChart
            colors={colors}
            margin={{
              left: 10,
              right: 10,
              top: 10,
              bottom: 10,
            }}
            series={[
              {
                data: data,
                innerRadius: 62,
                outerRadius: 82,
                paddingAngle: 0,
                highlightScope: { fade: 'global', highlight: 'item' },
              },
            ]}
            height={190}
            width={190}
            hideLegend
          >
            <PieCenterLabel primaryText={total.toLocaleString()} secondaryText="Total" />
          </PieChart>
        </Box>
        <Box sx={{ maxHeight: 150, overflowY: 'auto', pr: 1 }}>
          {data.map((item, index) => {
            const percentage = total === 0 ? 0 : (item.value / total) * 100;

            return (
              <Stack
                key={`${item.label}-${index}`}
                direction="row"
                sx={{ alignItems: 'center', gap: 2, pb: 2 }}
              >
                <Stack sx={{ gap: 1, flexGrow: 1 }}>
                  <Stack
                    direction="row"
                    sx={{
                      justifyContent: 'space-between',
                      alignItems: 'center',
                      gap: 2,
                    }}
                  >
                    <Typography variant="body2" sx={{ fontWeight: '500' }}>
                      {item.label}
                    </Typography>
                    <Typography variant="body2" sx={{ color: 'text.secondary' }}>
                      {percentage.toFixed(1)}%
                    </Typography>
                  </Stack>
                  <LinearProgress
                    variant="determinate"
                    aria-label={`Number of users for ${item.label}`}
                    value={percentage}
                    sx={{
                      [`& .${linearProgressClasses.bar}`]: {
                        backgroundColor: colors[index % colors.length],
                      },
                    }}
                  />
                </Stack>
              </Stack>
            );
          })}
        </Box>
      </CardContent>
    </Card>
  );
}
