import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import * as echarts from 'echarts/core';
import { BarChart, LineChart } from 'echarts/charts';
import { GridComponent, LegendComponent, TooltipComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
import { forkJoin } from 'rxjs';
import { ExerciseTrend, WeeklyVolume } from '../../core/api/models';
import { AnalyticsService } from '../../core/api/analytics.service';
import {
  ChartColors,
  exerciseNames,
  exerciseSeries,
  trendOption,
  volumeOption,
} from './analytics.view';

// Only the chart parts in use are registered, to keep the bundle small.
echarts.use([
  BarChart,
  LineChart,
  GridComponent,
  LegendComponent,
  TooltipComponent,
  CanvasRenderer,
]);

// Weekly volume and prescribed-versus-performed trends. The athlete sees their own; a coach passes athleteId.
// Each chart has a table beside it, because one series is light on contrast in light mode (dataviz: relief rule).
@Component({
  selector: 'app-analytics',
  imports: [RouterLink],
  templateUrl: './analytics.component.html',
  styleUrl: './analytics.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AnalyticsComponent {
  readonly athleteId = input<string>();

  private readonly analytics = inject(AnalyticsService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly weeks = signal<WeeklyVolume[] | null>(null);
  protected readonly trends = signal<ExerciseTrend[] | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly chosen = signal<string | null>(null);

  protected readonly exercises = computed(() => exerciseNames(this.trends() ?? []));
  protected readonly exercise = computed(() => this.chosen() ?? this.exercises()[0] ?? null);
  protected readonly points = computed(() => exerciseSeries(this.trends() ?? [], this.exercise()));

  private readonly volumeEl = viewChild<ElementRef<HTMLElement>>('volumeChart');
  private readonly trendEl = viewChild<ElementRef<HTMLElement>>('trendChart');
  private volumeChart?: echarts.ECharts;
  private trendChart?: echarts.ECharts;

  constructor() {
    toObservable(this.athleteId)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.reload());

    effect(() => {
      const el = this.volumeEl()?.nativeElement;
      const weeks = this.weeks();
      if (!el || !weeks) return;
      this.volumeChart ??= echarts.init(el);
      this.volumeChart.setOption(volumeOption(weeks, colors()), true);
    });

    effect(() => {
      const el = this.trendEl()?.nativeElement;
      const points = this.points();
      if (!el || this.trends() === null) return;
      this.trendChart ??= echarts.init(el);
      this.trendChart.setOption(trendOption(points, colors()), true);
    });

    this.destroyRef.onDestroy(() => {
      this.volumeChart?.dispose();
      this.trendChart?.dispose();
    });
  }

  @HostListener('window:resize')
  protected onResize(): void {
    this.volumeChart?.resize();
    this.trendChart?.resize();
  }

  protected choose(event: Event): void {
    this.chosen.set((event.target as HTMLSelectElement).value);
  }

  private reload(): void {
    const id = this.athleteId();
    forkJoin({ weeks: this.analytics.weeklyVolume(id), trends: this.analytics.trends(id) })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ weeks, trends }) => {
          this.weeks.set(weeks);
          this.trends.set(trends);
          this.chosen.set(null);
        },
        error: () => this.error.set('Could not load the analytics.'),
      });
  }
}

// Colors come from the global tokens, so light and dark mode both get the validated steps.
function colors(): ChartColors {
  const css = getComputedStyle(document.documentElement);
  const read = (name: string) => css.getPropertyValue(name).trim();
  return {
    performed: read('--series-performed'),
    prescribed: read('--series-prescribed'),
    muted: read('--text-muted'),
    grid: read('--grid'),
  };
}
