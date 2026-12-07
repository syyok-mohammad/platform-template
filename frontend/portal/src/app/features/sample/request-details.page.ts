import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DividerModule } from 'primeng/divider';
import { KnobModule } from 'primeng/knob';
import { MessageModule } from 'primeng/message';
import { ProgressSpinnerModule } from 'primeng/progressspinner';
import { TagModule } from 'primeng/tag';
import { TimelineModule } from 'primeng/timeline';
import { FormsModule } from '@angular/forms';
import { ApiError } from '../../core/api/api';
import { ServiceRequest } from '../../core/api/models';
import { AuthStore } from '../../core/auth/auth.store';
import { LanguageService } from '../../core/i18n/language.service';
import { SampleApi, STATUSES, prioritySeverity, statusSeverity } from './sample.api';

/** Read-only details: summary header, field grid, progress knob and a status timeline. */
@Component({
  selector: 'app-request-details',
  imports: [RouterLink, DatePipe, CurrencyPipe, FormsModule, TranslatePipe, ButtonModule, TagModule, DividerModule, KnobModule, TimelineModule,
    ProgressSpinnerModule, MessageModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <p-button icon="pi pi-arrow-left" styleClass="flip-rtl" [text]="true" [label]="'common.back' | translate" routerLink="/requests" />
        @if (request(); as r) {
          <h1>{{ r.title }}</h1>
          <p class="muted">{{ r.reference }} · {{ 'requests.requestedBy' | translate }} {{ r.requestedBy }}</p>
        }
      </div>
      @if (request() && auth.can('sample.write')) {
        <p-button [label]="'common.edit' | translate" icon="pi pi-pencil" [routerLink]="['/requests', id(), 'edit']" />
      }
    </div>

    @if (error()) {
      <p-message severity="error" [text]="error()! | translate" />
    } @else if (!request()) {
      <div class="app-card center"><p-progress-spinner strokeWidth="4" [style]="{ width: '48px', height: '48px' }" /></div>
    } @else {
      @let r = request()!;
      <div class="details-grid">
        <section class="app-card">
          <div class="tag-row">
            <p-tag [value]="'enums.status.' + r.status | translate" [severity]="statusOf(r.status)" [rounded]="true" />
            <p-tag [value]="'enums.priority.' + r.priority | translate" [severity]="priority(r.priority)" />
            <p-tag [value]="'enums.category.' + r.category | translate" severity="secondary" />
          </div>
          <h3>{{ 'requests.description' | translate }}</h3>
          <p class="prewrap">{{ r.description || ('common.none' | translate) }}</p>
          <p-divider />
          <dl class="fields">
            <dt>{{ 'requests.channel' | translate }}</dt><dd>{{ r.channel ? ('channels.' + r.channel | translate) : '—' }}</dd>
            <dt>{{ 'requests.dueDate' | translate }}</dt><dd>{{ r.dueDate ? (r.dueDate | date: 'longDate' : undefined : language.locale()) : '—' }}</dd>
            <dt>{{ 'requests.cost' | translate }}</dt><dd>{{ r.estimatedCost == null ? '—' : (r.estimatedCost | currency: 'SAR' : 'symbol' : '1.2-2' : language.locale()) }}</dd>
            <dt>{{ 'requests.tags' | translate }}</dt>
            <dd>@for (t of r.tags; track t) { <span class="chip">{{ 'tags.' + t | translate }}</span> } @empty { — }</dd>
            <dt>{{ 'requests.notify' | translate }}</dt><dd>{{ (r.notifyByEmail ? 'common.yes' : 'common.no') | translate }}</dd>
            <dt>{{ 'requests.contactEmail' | translate }}</dt><dd><bdi>{{ r.contactEmail || '—' }}</bdi></dd>
            <dt>{{ 'requests.contactPhone' | translate }}</dt><dd><bdi>{{ r.contactPhone || '—' }}</bdi></dd>
            <dt>{{ 'requests.created' | translate }}</dt><dd>{{ r.createdAt | date: 'medium' : undefined : language.locale() }}</dd>
            <dt>{{ 'requests.updated' | translate }}</dt><dd>{{ r.updatedAt ? (r.updatedAt | date: 'medium' : undefined : language.locale()) : '—' }}</dd>
          </dl>
        </section>
        <aside class="side-stack">
          <section class="app-card center">
            <h3>{{ 'requests.progress' | translate }}</h3>
            <p-knob [ngModel]="r.progress" [readonly]="true" valueTemplate="{value}%" [size]="140" />
          </section>
          <section class="app-card">
            <h3>{{ 'requests.lifecycle' | translate }}</h3>
            <p-timeline [value]="timeline(r)">
              <ng-template #marker let-s>
                <span class="tl-marker" [class.done]="s.done"><i [class]="s.done ? 'pi pi-check' : 'pi pi-circle'"></i></span>
              </ng-template>
              <ng-template #content let-s><span [class.muted]="!s.done">{{ 'enums.status.' + s.status | translate }}</span></ng-template>
            </p-timeline>
          </section>
        </aside>
      </div>
    }
  `
})
export class RequestDetailsPage implements OnInit {
  private readonly api = inject(SampleApi);
  protected readonly auth = inject(AuthStore);
  protected readonly language = inject(LanguageService);
  readonly id = input.required<string>();
  protected readonly request = signal<ServiceRequest | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly statusOf = statusSeverity;
  protected readonly priority = prioritySeverity;

  async ngOnInit(): Promise<void> {
    try {
      this.request.set(await this.api.get(this.id()));
    } catch (e) {
      this.error.set(ApiError.from(e).code);
    }
  }

  protected timeline(r: ServiceRequest): { status: string; done: boolean }[] {
    const path = r.status === 'Rejected' ? ['Draft', 'Submitted', 'Rejected'] : STATUSES.filter(s => s !== 'Rejected');
    const reached = path.indexOf(r.status);
    return path.map((status, i) => ({ status, done: i <= reached }));
  }
}
