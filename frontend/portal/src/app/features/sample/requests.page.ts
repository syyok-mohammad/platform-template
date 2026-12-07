import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { ProgressBarModule } from 'primeng/progressbar';
import { SelectModule } from 'primeng/select';
import { Table, TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { ApiError } from '../../core/api/api';
import { RequestStatus, ServiceRequest, toPageQuery } from '../../core/api/models';
import { AuthStore } from '../../core/auth/auth.store';
import { LanguageService } from '../../core/i18n/language.service';
import { SampleApi, STATUSES, prioritySeverity, statusSeverity } from './sample.api';

/** Listing: search, status filter, sorting and paging all on the server (lazy table); row actions. */
@Component({
  selector: 'app-requests',
  imports: [FormsModule, RouterLink, DatePipe, DecimalPipe, TranslatePipe, TableModule, TagModule, ButtonModule, InputTextModule, IconFieldModule,
    InputIconModule, SelectModule, ProgressBarModule, ConfirmDialogModule],
  providers: [ConfirmationService],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <h1>{{ 'requests.title' | translate }}</h1>
        <p class="muted">{{ 'requests.subtitle' | translate }}</p>
      </div>
      @if (auth.can('sample.write')) {
        <p-button [label]="'requests.new' | translate" icon="pi pi-plus" routerLink="/requests/new" />
      }
    </div>

    <div class="app-card">
      <div class="toolbar">
        <p-iconfield>
          <p-inputicon styleClass="pi pi-search" />
          <input pInputText [(ngModel)]="search" (keyup.enter)="reload()" [placeholder]="'requests.search' | translate" />
        </p-iconfield>
        <p-select [options]="statusOptions" [(ngModel)]="status" (onChange)="reload()" [showClear]="true" [placeholder]="'requests.allStatuses' | translate"
                  optionLabel="label" optionValue="value" styleClass="toolbar-select">
          <ng-template #item let-o>{{ o.label | translate }}</ng-template>
          <ng-template #selectedItem let-o>{{ o.label | translate }}</ng-template>
        </p-select>
        <span class="app-spacer"></span>
        <p-button icon="pi pi-refresh" [text]="true" [rounded]="true" (onClick)="reload()" [ariaLabel]="'common.refresh' | translate" />
      </div>

      <!-- Lazy table: paging and sorting happen on the server (GET /sample/requests?page=&pageSize=&sort=). -->
      <p-table #table [value]="rows()" [lazy]="true" (onLazyLoad)="load($event)" [totalRecords]="total()" [loading]="loading()"
               [paginator]="true" [rows]="10" [rowsPerPageOptions]="[10, 25, 50]" dataKey="id" [sortField]="'createdAt'" [sortOrder]="-1" [tableStyle]="{ 'min-width': '60rem' }" [rowHover]="true">
        <ng-template #header>
          <tr>
            <th pSortableColumn="reference">{{ 'requests.reference' | translate }} <p-sortIcon field="reference" /></th>
            <th pSortableColumn="title">{{ 'requests.titleField' | translate }} <p-sortIcon field="title" /></th>
            <th pSortableColumn="category">{{ 'requests.category' | translate }} <p-sortIcon field="category" /></th>
            <th pSortableColumn="priority">{{ 'requests.priority' | translate }} <p-sortIcon field="priority" /></th>
            <th pSortableColumn="status">{{ 'requests.status' | translate }} <p-sortIcon field="status" /></th>
            <th>{{ 'requests.progress' | translate }}</th>
            <th pSortableColumn="estimatedCost" class="num">{{ 'requests.cost' | translate }} <p-sortIcon field="estimatedCost" /></th>
            <th pSortableColumn="createdAt">{{ 'requests.created' | translate }} <p-sortIcon field="createdAt" /></th>
            <th></th>
          </tr>
        </ng-template>
        <ng-template #body let-r>
          <tr>
            <td><a [routerLink]="['/requests', r.id]" class="link">{{ r.reference }}</a></td>
            <td>{{ r.title }}
              @for (t of r.tags; track t) { <span class="chip">{{ 'tags.' + t | translate }}</span> }
            </td>
            <td>{{ 'enums.category.' + r.category | translate }}</td>
            <td><p-tag [value]="'enums.priority.' + r.priority | translate" [severity]="priority(r.priority)" /></td>
            <td><p-tag [value]="'enums.status.' + r.status | translate" [severity]="statusOf(r.status)" [rounded]="true" /></td>
            <td class="progress-cell"><p-progressbar [value]="r.progress" [showValue]="false" /></td>
            <td class="num">{{ r.estimatedCost == null ? '—' : (r.estimatedCost | number: '1.2-2') }}</td>
            <td>{{ r.createdAt | date: 'mediumDate' : undefined : language.locale() }}</td>
            <td class="actions">
              <p-button icon="pi pi-eye" [text]="true" [rounded]="true" [routerLink]="['/requests', r.id]" [ariaLabel]="'common.view' | translate" />
              @if (auth.can('sample.write')) {
                <p-button icon="pi pi-pencil" [text]="true" [rounded]="true" [routerLink]="['/requests', r.id, 'edit']" [ariaLabel]="'common.edit' | translate" />
                <p-button icon="pi pi-trash" [text]="true" [rounded]="true" severity="danger" (onClick)="confirmDelete(r)" [ariaLabel]="'common.delete' | translate" />
              }
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr><td colspan="9" class="empty">{{ 'requests.empty' | translate }}</td></tr>
        </ng-template>
      </p-table>
    </div>
    <p-confirmdialog />
  `
})
export class RequestsPage {
  private readonly table = viewChild.required<Table>('table');
  private readonly api = inject(SampleApi);
  private readonly messages = inject(MessageService);
  private readonly confirm = inject(ConfirmationService);
  private readonly translate = inject(TranslateService);
  protected readonly router = inject(Router);
  protected readonly auth = inject(AuthStore);
  protected readonly language = inject(LanguageService);

  protected readonly rows = signal<ServiceRequest[]>([]);
  protected readonly total = signal(0);
  private last: TableLazyLoadEvent = { first: 0, rows: 10, sortField: 'createdAt', sortOrder: -1 };
  protected readonly loading = signal(false);
  protected readonly statusOptions = STATUSES.map(s => ({ value: s, label: `enums.status.${s}` }));
  protected readonly statusOf = statusSeverity;
  protected readonly priority = prioritySeverity;
  protected search = '';
  protected status: RequestStatus | null = null;

  /** New filter: back to the first page; the table then raises onLazyLoad. */
  protected reload(): void {
    this.table().first = 0;
    void this.load({ ...this.last, first: 0 });
  }

  protected async load(event: TableLazyLoadEvent = this.last): Promise<void> {
    this.last = event;
    this.loading.set(true);
    try {
      const page = await this.api.list({ ...toPageQuery(event), search: this.search, status: this.status });
      this.rows.set(page.items);
      this.total.set(page.total);
    } catch (e) {
      this.messages.add({ severity: 'error', summary: this.translate.instant(ApiError.from(e).code) });
    } finally {
      this.loading.set(false);
    }
  }

  protected confirmDelete(row: ServiceRequest): void {
    this.confirm.confirm({
      header: this.translate.instant('common.confirm'),
      message: this.translate.instant('requests.deleteConfirm', { reference: row.reference }),
      icon: 'pi pi-exclamation-triangle',
      acceptButtonProps: { label: this.translate.instant('common.delete'), severity: 'danger' },
      rejectButtonProps: { label: this.translate.instant('common.cancel'), severity: 'secondary', text: true },
      accept: async () => {
        await this.api.remove(row.id);
        this.messages.add({ severity: 'success', summary: this.translate.instant('requests.deleted') });
        await this.load();
      }
    });
  }
}
