import {
  Bar,
  CartesianGrid,
  ComposedChart,
  Legend,
  Line,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import type { ProgressMetric, ProgressSeriesDto } from "../../types/progress.types";
import { formatFullDate, formatNumber, formatShortDate, getSeriesMeta } from "./progressFormat";

interface ProgressChartProps {
  metric: ProgressMetric;
  series: ProgressSeriesDto[];
}

type ChartRow = Record<string, string | number | null>;

const TARGET_SUFFIX = "__target";

/** Chỉ số vẽ dạng cột; macros và cân nặng vẽ đường. */
const BAR_METRICS: ReadonlySet<ProgressMetric> = new Set(["calories", "water", "steps", "sleep"]);

/** Gộp các series thành một hàng mỗi ngày: { date, kcal, kcal__target, ... }. */
function toRows(series: ProgressSeriesDto[]): ChartRow[] {
  const first = series[0];
  if (!first) return [];

  return first.points.map((point, index) => {
    const row: ChartRow = { date: point.date };
    for (const s of series) {
      const p = s.points[index];
      row[s.key] = p?.value ?? null;
      row[s.key + TARGET_SUFFIX] = p?.target ?? null;
    }
    return row;
  });
}

export function ProgressChart({ metric, series }: ProgressChartProps) {
  const rows = toRows(series);
  const unit = series[0]?.unit ?? "";
  const hasTargets = series.some((s) => s.points.some((p) => p.target !== null));

  return (
    <div className="h-80 w-full">
      <ResponsiveContainer width="100%" height="100%">
        <ComposedChart data={rows} margin={{ top: 8, right: 16, bottom: 0, left: 0 }}>
          <CartesianGrid stroke="#1e293b" strokeDasharray="3 3" />
          <XAxis
            dataKey="date"
            tickFormatter={(value: string) => formatShortDate(value)}
            stroke="#64748b"
            tick={{ fontSize: 12 }}
            minTickGap={16}
          />
          <YAxis
            stroke="#64748b"
            tick={{ fontSize: 12 }}
            width={56}
            domain={metric === "weight" ? ["dataMin - 1", "dataMax + 1"] : [0, "auto"]}
            tickFormatter={(value: number) => formatNumber(value)}
          />
          <Tooltip
            contentStyle={{ backgroundColor: "#0f172a", border: "1px solid #334155", borderRadius: 8 }}
            labelStyle={{ color: "#e2e8f0" }}
            labelFormatter={(label) => formatFullDate(String(label))}
            formatter={(value, name) => [
              typeof value === "number" ? `${formatNumber(value)} ${unit}` : "—",
              name,
            ]}
          />
          {/* Sắp theo dataKey để mỗi chỉ số đứng cạnh đường mục tiêu của nó (kcal, kcal__target, ...). */}
          <Legend wrapperStyle={{ fontSize: 12 }} itemSorter="dataKey" />

          {series.map((s) => {
            const meta = getSeriesMeta(s.key);
            return BAR_METRICS.has(metric) ? (
              <Bar
                key={s.key}
                dataKey={s.key}
                name={meta.label}
                fill={meta.color}
                radius={[4, 4, 0, 0]}
                isAnimationActive={false}
              />
            ) : (
              <Line
                key={s.key}
                type="linear"
                dataKey={s.key}
                name={meta.label}
                stroke={meta.color}
                strokeWidth={2}
                dot={{ r: 3 }}
                connectNulls={false}
                isAnimationActive={false}
              />
            );
          })}

          {/* Mục tiêu từng ngày: bậc thang, ngày chưa có mục tiêu để trống. */}
          {hasTargets &&
            series.map((s) => {
              const meta = getSeriesMeta(s.key);
              return (
                <Line
                  key={s.key + TARGET_SUFFIX}
                  type="stepAfter"
                  dataKey={s.key + TARGET_SUFFIX}
                  name={`Mục tiêu ${meta.label.toLowerCase()}`}
                  stroke={meta.color}
                  strokeOpacity={0.7}
                  strokeDasharray="6 4"
                  strokeWidth={1.5}
                  dot={false}
                  activeDot={false}
                  connectNulls={false}
                  isAnimationActive={false}
                />
              );
            })}
        </ComposedChart>
      </ResponsiveContainer>
    </div>
  );
}
