import type { EChartsCoreOption } from 'echarts/core';
import { ExerciseTrend, WeeklyVolume } from '../../core/api/models';

// Pure shaping for the analytics charts. The screen draws these; the rules live here so they can be tested.

export interface SessionPoint {
  date: string;
  prescribedKg: number | null;
  performedKg: number | null;
  completedSets: number;
  volumeKg: number;
}

export interface ChartColors {
  performed: string;
  prescribed: string;
  muted: string;
  grid: string;
}

export function exerciseNames(rows: ExerciseTrend[]): string[] {
  return [...new Set(rows.map((r) => r.exerciseName))].sort((a, b) => a.localeCompare(b));
}

// One point per session for one exercise, oldest first. Two prescribed lines with the same name on one day
// are merged: the heaviest weights win, and sets and volume add up.
export function exerciseSeries(rows: ExerciseTrend[], exercise: string | null): SessionPoint[] {
  if (!exercise) return [];
  const byDate = new Map<string, SessionPoint>();
  for (const row of rows) {
    if (row.exerciseName !== exercise) continue;
    const point = byDate.get(row.sessionDate) ?? {
      date: row.sessionDate,
      prescribedKg: null,
      performedKg: null,
      completedSets: 0,
      volumeKg: 0,
    };
    point.prescribedKg = heaviest(point.prescribedKg, row.prescribedMaxWeightKg);
    point.performedKg = heaviest(point.performedKg, row.performedMaxWeightKg);
    point.completedSets += row.completedSets;
    point.volumeKg += row.performedVolumeKg;
    byDate.set(row.sessionDate, point);
  }
  return [...byDate.values()].sort((a, b) => a.date.localeCompare(b.date));
}

function heaviest(a: number | null, b: number | null): number | null {
  if (a === null) return b;
  if (b === null) return a;
  return Math.max(a, b);
}

export function volumeOption(weeks: WeeklyVolume[], c: ChartColors): EChartsCoreOption {
  return {
    grid: { left: 56, right: 16, top: 24, bottom: 32 },
    tooltip: { trigger: 'axis' },
    xAxis: {
      type: 'category',
      data: weeks.map((w) => w.weekStart),
      axisLabel: { color: c.muted },
      axisLine: { lineStyle: { color: c.muted } },
    },
    yAxis: {
      type: 'value',
      name: 'kg',
      nameTextStyle: { color: c.muted },
      axisLabel: { color: c.muted },
      splitLine: { lineStyle: { color: c.grid } },
    },
    series: [
      {
        type: 'bar',
        name: 'Volume (kg)',
        data: weeks.map((w) => w.volumeKg),
        barMaxWidth: 32,
        itemStyle: { color: c.performed, borderRadius: [4, 4, 0, 0] },
      },
    ],
  };
}

// Prescribed versus performed top weight for one exercise, one point per session.
export function trendOption(points: SessionPoint[], c: ChartColors): EChartsCoreOption {
  return {
    grid: { left: 56, right: 16, top: 40, bottom: 32 },
    legend: { top: 0, textStyle: { color: c.muted } },
    tooltip: { trigger: 'axis' },
    xAxis: {
      type: 'category',
      data: points.map((p) => p.date),
      axisLabel: { color: c.muted },
      axisLine: { lineStyle: { color: c.muted } },
    },
    yAxis: {
      type: 'value',
      name: 'kg',
      nameTextStyle: { color: c.muted },
      axisLabel: { color: c.muted },
      splitLine: { lineStyle: { color: c.grid } },
    },
    series: [
      {
        type: 'line',
        name: 'Prescribed',
        data: points.map((p) => p.prescribedKg),
        symbol: 'circle',
        symbolSize: 8,
        itemStyle: { color: c.prescribed },
        lineStyle: { color: c.prescribed, width: 2 },
      },
      {
        type: 'line',
        name: 'Performed',
        data: points.map((p) => p.performedKg),
        symbol: 'circle',
        symbolSize: 8,
        itemStyle: { color: c.performed },
        lineStyle: { color: c.performed, width: 2 },
      },
    ],
  };
}
