import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { ChartModule } from 'primeng/chart';
import { MessageModule } from 'primeng/message';
import { ApiError } from '../../core/api/api';
import { CountItem, RequestStats } from '../../core/api/models';
import { LanguageService } from '../../core/i18n/language.service';
import { ThemeService } from '../../core/theme/theme.service';
import { SampleApi } from './sample.api';

/** Demo data used when there are no requests yet, so the page shows every chart type on a fresh install. */
const DEMO: RequestStats = {
  total: 128, totalEstimatedCost: 482300,
  byStatus: [{ key: 'Completed', count: 54 }, { key: 'InProgress', count: 31 }, { key: 'Submitted', count: 27 }, { key: 'Rejected', count: 9 }, { key: 'Draft', count: 7 }],
  byCategory: [{ key: 'Access', count: 38 }, { key: 'Data', count: 22 }, { key: 'Hardware', count: 29 }, { key: 'Other', count: 9 }, { key: 'Software', count: 30 }],
  byPriority: [{ key: 'Critical', count: 8 }, { key: 'High', count: 26 }, { key: 'Low', count: 41 }, { key: 'Medium', count: 53 }],
  perMonth: [{ key: 'M-5', count: 12 }, { key: 'M-4', count: 18 }, { key: 'M-3', count: 15 }, { key: 'M-2', count: 24 }, { key: 'M-1', count: 27 }, { key: 'M-0', count: 32 }]
};

const PALETTE = ['#2563eb', '#16a34a', '#f59e0b', '#dc2626', '#7c3aed', '#0891b2', '#db2777'];

/**
 * Charts with PrimeNG <p-chart> (Chart.js): KPI tiles, bar, doughnut, line, pie and polar area. Labels are translated, legends and
 * tooltips switch to RTL in Arabic, and colours follow the light / dark theme.
 */
@Component({
  selector: 'app-charts',
  imports: [DecimalPipe, TranslatePipe, ChartModule, ButtonModule, MessageModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <h1>{{ 'charts.title' | translate }}</h1>
        <p class="muted">{{ 'charts.subtitle' | translate }}</p>
      </div>
      <p-button icon="pi pi-refresh" [label]="'common.refresh' | translate" [outlined]="true" (onClick)="load()" />
    </div>

    @if (demo()) { <p-message severity="info" [text]="'charts.demo' | translate" styleClass="mb-3" /> }
    @if (error()) { <p-message severity="error" [text]="error()! | translate" styleClass="mb-3" /> }

    <div class="kpis">
      <div class="kpi app-card"><span class="muted">{{ 'charts.total' | translate }}</span><strong>{{ stats().total | number }}</strong></div>
      <div class="kpi app-card"><span class="muted">{{ 'charts.open' | translate }}</span><strong>{{ open() | number }}</strong></div>
      <div class="kpi app-card"><span class="muted">{{ 'charts.completionRate' | translate }}</span><strong>{{ completion() | number: '1.0-0' }}%</strong></div>
      <div class="kpi app-card"><span class="muted">{{ 'charts.cost' | translate }}</span><strong>{{ stats().totalEstimatedCost | number: '1.0-0' }}</strong></div>
    </div>

    <div class="chart-grid">
      <section class="app-card span-2"><h3>{{ 'charts.perMonth' | translate }}</h3>
        <p-chart type="line" [data]="lineData()" [options]="axisOptions()" height="280px" /></section>
      <section class="app-card"><h3>{{ 'charts.byStatus' | translate }}</h3>
        <p-chart type="doughnut" [data]="statusData()" [options]="roundOptions()" height="280px" /></section>
      <section class="app-card"><h3>{{ 'charts.byCategory' | translate }}</h3>
        <p-chart type="bar" [data]="categoryData()" [options]="axisOptions()" height="280px" /></section>
      <section class="app-card"><h3>{{ 'charts.byPriority' | translate }}</h3>
        <p-chart type="pie" [data]="priorityData()" [options]="roundOptions()" height="280px" /></section>
      <section class="app-card"><h3>{{ 'charts.categoryPolar' | translate }}</h3>
        <p-chart type="polarArea" [data]="polarData()" [options]="polarOptions()" height="280px" /></section>
    </div>
  `
})
export class ChartsPage implements OnInit {
  private readonly api = inject(SampleApi);
  private readonly translate = inject(TranslateService);
  private readonly language = inject(LanguageService);
  private readonly theme = inject(ThemeService);

  protected readonly stats = signal<RequestStats>(DEMO);
  protected readonly demo = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly open = computed(() => this.count(this.stats().byStatus, 'Submitted') + this.count(this.stats().byStatus, 'InProgress'));
  protected readonly completion = computed(() => (this.stats().total ? (this.count(this.stats().byStatus, 'Completed') * 100) / this.stats().total : 0));

  // Re-computed when the language or theme changes: labels, direction and colours follow.
  private readonly text = computed(() => {
    this.language.current();
    return (key: string) => this.translate.instant(key) as string;
  });
  private readonly colors = computed(() => {
    const dark = this.theme.mode() === 'dark';
    return { text: dark ? '#e2e8f0' : '#334155', grid: dark ? 'rgba(148,163,184,.2)' : 'rgba(100,116,139,.15)' };
  });

  protected readonly statusData = computed(() => this.dataset(this.stats().byStatus, 'enums.status.'));
  protected readonly categoryData = computed(() => this.dataset(this.stats().byCategory, 'enums.category.', true));
  protected readonly priorityData = computed(() => this.dataset(this.stats().byPriority, 'enums.priority.'));
  protected readonly polarData = computed(() => this.dataset(this.stats().byCategory, 'enums.category.'));
  protected readonly lineData = computed(() => {
    const t = this.text();
    const points = this.stats().perMonth;
    return {
      labels: points.map(p => this.monthLabel(p.key)),
      datasets: [{
        label: t('charts.requests'), data: points.map(p => p.count), borderColor: PALETTE[0], backgroundColor: 'rgba(37,99,235,.15)', fill: true, tension: 0.35
      }]
    };
  });

  protected readonly axisOptions = computed(() => {
    const c = this.colors();
    const rtl = this.language.current() === 'ar';
    return {
      maintainAspectRatio: false, locale: this.language.locale(),
      plugins: { legend: { rtl, labels: { color: c.text } }, tooltip: { rtl, textDirection: rtl ? 'rtl' : 'ltr' } },
      scales: {
        x: { reverse: rtl, ticks: { color: c.text }, grid: { color: c.grid } },
        y: { position: rtl ? 'right' : 'left', beginAtZero: true, ticks: { color: c.text, precision: 0 }, grid: { color: c.grid } }
      }
    };
  });
  protected readonly roundOptions = computed(() => {
    const rtl = this.language.current() === 'ar';
    return {
      maintainAspectRatio: false, locale: this.language.locale(),
      plugins: { legend: { position: 'bottom', rtl, labels: { color: this.colors().text, usePointStyle: true } }, tooltip: { rtl } }
    };
  });
  protected readonly polarOptions = computed(() => ({
    ...this.roundOptions(),
    scales: { r: { grid: { color: this.colors().grid }, ticks: { display: false } } }
  }));

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.error.set(null);
    try {
      const stats = await this.api.stats();
      this.demo.set(stats.total === 0);
      this.stats.set(stats.total === 0 ? DEMO : stats);
    } catch (e) {
      this.error.set(ApiError.from(e).code);
    }
  }

  private dataset(items: CountItem[], prefix: string, single = false) {
    const t = this.text();
    return {
      labels: items.map(i => t(prefix + i.key)),
      datasets: [{
        label: t('charts.requests'), data: items.map(i => i.count),
        backgroundColor: single ? PALETTE[0] : items.map((_, i) => PALETTE[i % PALETTE.length]), borderRadius: single ? 6 : 0
      }]
    };
  }

  private monthLabel(key: string): string {
    if (!/^\d{4}-\d{2}$/.test(key)) {
      const back = Number(key.split('-')[1] ?? 0);
      const d = new Date();
      d.setMonth(d.getMonth() - back);
      return d.toLocaleDateString(this.language.locale(), { month: 'short' });
    }
    const [y, m] = key.split('-').map(Number);
    return new Date(y, m - 1, 1).toLocaleDateString(this.language.locale(), { month: 'short', year: '2-digit' });
  }

  private count(items: CountItem[], key: string): number {
    return items.find(i => i.key === key)?.count ?? 0;
  }
}
