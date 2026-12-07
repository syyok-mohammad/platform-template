import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MenuModule } from 'primeng/menu';
import { MultiSelectModule } from 'primeng/multiselect';
import { Table, TableLazyLoadEvent, TableModule } from 'primeng/table';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { TagModule } from 'primeng/tag';
import { MenuItem } from 'primeng/api';
import { Api, ApiError } from '../../core/api/api';
import { PagedResult, RoleGrant, UserRow, toPageQuery } from '../../core/api/models';
import { FeaturesService } from '../../core/features/features.service';
import { LanguageService } from '../../core/i18n/language.service';

/** Users and roles (permission platform.users.manage): local account creation, roles, reset password / 2FA, unlock, enable/disable. */
@Component({
  selector: 'app-users',
  imports: [FormsModule, DatePipe, TranslatePipe, TableModule, TagModule, ButtonModule, DialogModule, InputTextModule, MultiSelectModule, MenuModule, IconFieldModule, InputIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div><h1>{{ 'users.title' | translate }}</h1><p class="muted">{{ 'users.subtitle' | translate }}</p></div>
      @if (features.enabled('localAccounts')) {
        <p-button [label]="'users.newLocal' | translate" icon="pi pi-user-plus" (onClick)="openCreate()" />
      }
    </div>
    <div class="app-card">
      <div class="toolbar">
        <p-iconfield>
          <p-inputicon styleClass="pi pi-search" />
          <input pInputText [(ngModel)]="search" (keyup.enter)="reload()" [placeholder]="'users.search' | translate" />
        </p-iconfield>
      </div>
      <p-table #table [value]="users()" [lazy]="true" (onLazyLoad)="load($event)" [totalRecords]="total()" [loading]="loading()"
               [paginator]="true" [rows]="15" [rowsPerPageOptions]="[15, 30, 60]" dataKey="id" [rowHover]="true" sortField="userName" [sortOrder]="1">
        <ng-template #header>
          <tr>
            <th pSortableColumn="userName">{{ 'users.userName' | translate }} <p-sortIcon field="userName" /></th>
            <th>{{ 'users.name' | translate }}</th>
            <th pSortableColumn="provider">{{ 'users.provider' | translate }} <p-sortIcon field="provider" /></th>
            <th>{{ 'users.roles' | translate }}</th>
            <th>{{ 'users.status' | translate }}</th>
            <th pSortableColumn="lastSignInAt">{{ 'users.lastSignIn' | translate }} <p-sortIcon field="lastSignInAt" /></th>
            <th></th>
          </tr>
        </ng-template>
        <ng-template #body let-u>
          <tr>
            <td><bdi>{{ u.userName }}</bdi></td>
            <td>{{ language.current() === 'ar' && u.displayNameAr ? u.displayNameAr : u.displayName }}</td>
            <td><p-tag [value]="u.provider" severity="secondary" /></td>
            <td>@for (r of u.roles; track r) { <span class="chip">{{ r }}</span> }</td>
            <td><p-tag [value]="(u.isActive ? 'users.active' : 'users.disabled') | translate" [severity]="u.isActive ? 'success' : 'danger'" /></td>
            <td>{{ u.lastSignInAt ? (u.lastSignInAt | date: 'short' : undefined : language.locale()) : '—' }}</td>
            <td class="actions">
              <p-button icon="pi pi-ellipsis-v" [text]="true" [rounded]="true" (onClick)="openMenu($event, u, menu)" [ariaLabel]="'common.actions' | translate" />
            </td>
          </tr>
        </ng-template>
      </p-table>
      <p-menu #menu [model]="menuItems()" [popup]="true" appendTo="body" />
    </div>

    <p-dialog [(visible)]="createVisible" [modal]="true" [header]="'users.newLocal' | translate" [style]="{ width: '32rem' }">
      <div class="form-stack">
        <label class="field"><span>{{ 'users.userName' | translate }}</span><input pInputText [(ngModel)]="draft.userName" dir="ltr" /></label>
        <label class="field"><span>{{ 'users.displayName' | translate }}</span><input pInputText [(ngModel)]="draft.displayName" /></label>
        <label class="field"><span>{{ 'users.displayNameAr' | translate }}</span><input pInputText [(ngModel)]="draft.displayNameAr" dir="rtl" /></label>
        <label class="field"><span>{{ 'users.email' | translate }}</span><input pInputText [(ngModel)]="draft.email" dir="ltr" /></label>
        <label class="field"><span>{{ 'users.roles' | translate }}</span>
          <p-multiselect [options]="roleNames()" [(ngModel)]="draft.roles" display="chip" [fluid]="true" appendTo="body" /></label>
        @if (createError()) { <small class="error-text">{{ createError()! | translate }}</small> }
      </div>
      <ng-template #footer>
        <p-button [label]="'common.cancel' | translate" [text]="true" severity="secondary" (onClick)="createVisible = false" />
        <p-button [label]="'common.save' | translate" (onClick)="create()" />
      </ng-template>
    </p-dialog>

    <p-dialog [(visible)]="rolesVisible" [modal]="true" [header]="'users.editRoles' | translate" [style]="{ width: '28rem' }">
      <p-multiselect [options]="roleNames()" [(ngModel)]="editRoles" display="chip" [fluid]="true" appendTo="body" />
      <ng-template #footer>
        <p-button [label]="'common.cancel' | translate" [text]="true" severity="secondary" (onClick)="rolesVisible = false" />
        <p-button [label]="'common.save' | translate" (onClick)="saveRoles()" />
      </ng-template>
    </p-dialog>

    <p-dialog [(visible)]="secretVisible" [modal]="true" [header]="'users.temporaryPassword' | translate" [style]="{ width: '28rem' }">
      <p>{{ 'users.temporaryPasswordHint' | translate }}</p>
      <code class="secret" dir="ltr">{{ secret() }}</code>
    </p-dialog>
  `
})
export class UsersPage implements OnInit {
  private readonly api = inject(Api);
  private readonly messages = inject(MessageService);
  private readonly translate = inject(TranslateService);
  protected readonly features = inject(FeaturesService);
  protected readonly language = inject(LanguageService);

  private readonly table = viewChild.required<Table>('table');
  protected readonly users = signal<UserRow[]>([]);
  protected readonly total = signal(0);
  protected search = '';
  private last: TableLazyLoadEvent = { first: 0, rows: 15, sortField: 'userName', sortOrder: 1 };
  protected readonly roleNames = signal<string[]>([]);
  protected readonly loading = signal(false);
  protected readonly menuItems = signal<MenuItem[]>([]);
  protected readonly createError = signal<string | null>(null);
  protected readonly secret = signal('');
  protected createVisible = false;
  protected rolesVisible = false;
  protected secretVisible = false;
  protected editRoles: string[] = [];
  protected draft = { userName: '', displayName: '', displayNameAr: '', email: '', roles: ['Member'] };
  private selected: UserRow | null = null;

  async ngOnInit(): Promise<void> {
    this.roleNames.set((await this.api.get<RoleGrant[]>('/platform/roles')).map(r => r.role));
  }

  protected reload(): void {
    this.table().first = 0;
    void this.load({ ...this.last, first: 0 });
  }

  /** GET /platform/users?search=&page=&pageSize=&sort= (server-side paging and sorting). */
  protected async load(event: TableLazyLoadEvent = this.last): Promise<void> {
    this.last = event;
    this.loading.set(true);
    try {
      const page = await this.api.get<PagedResult<UserRow>>('/platform/users', { ...toPageQuery(event), search: this.search });
      this.users.set(page.items);
      this.total.set(page.total);
    } finally {
      this.loading.set(false);
    }
  }

  protected openMenu(event: Event, user: UserRow, menu: { toggle(e: Event): void }): void {
    this.selected = user;
    const t = (k: string) => this.translate.instant(k) as string;
    const local = user.provider === 'local';
    this.menuItems.set([
      { label: t('users.editRoles'), icon: 'pi pi-shield', command: () => { this.editRoles = [...user.roles]; this.rolesVisible = true; } },
      { label: t('users.resetPassword'), icon: 'pi pi-key', visible: local, command: () => this.act('reset-password', true) },
      { label: t('users.unlock'), icon: 'pi pi-lock-open', visible: local, command: () => this.act('unlock') },
      { label: t('users.resetTwoFactor'), icon: 'pi pi-mobile', visible: local && this.features.setting<boolean>('localAccounts', 'twoFactor') === true,
        command: () => this.act('reset-two-factor') },
      { separator: true },
      user.isActive
        ? { label: t('users.disable'), icon: 'pi pi-ban', command: () => this.act('disable') }
        : { label: t('users.enable'), icon: 'pi pi-check-circle', command: () => this.act('enable') }
    ]);
    menu.toggle(event);
  }

  protected openCreate(): void {
    this.draft = { userName: '', displayName: '', displayNameAr: '', email: '', roles: ['Member'] };
    this.createError.set(null);
    this.createVisible = true;
  }

  protected async create(): Promise<void> {
    try {
      const created = await this.api.post<{ temporaryPassword: string }>('/platform/users', this.draft);
      this.createVisible = false;
      this.secret.set(created.temporaryPassword);
      this.secretVisible = true;
      await this.load();
    } catch (e) {
      const err = ApiError.from(e);
      this.createError.set(Object.values(err.errors).flat()[0] ?? err.code);
    }
  }

  protected async saveRoles(): Promise<void> {
    await this.run(() => this.api.put(`/platform/users/${this.selected!.id}/roles`, { roles: this.editRoles }));
    this.rolesVisible = false;
  }

  private act(action: string, showsSecret = false): Promise<void> {
    return this.run(async () => {
      const result = await this.api.post<{ temporaryPassword?: string } | null>(`/platform/users/${this.selected!.id}/${action}`);
      if (showsSecret && result?.temporaryPassword) {
        this.secret.set(result.temporaryPassword);
        this.secretVisible = true;
      }
    });
  }

  private async run(call: () => Promise<unknown>): Promise<void> {
    try {
      await call();
      this.messages.add({ severity: 'success', summary: this.translate.instant('common.done') });
      await this.load();
    } catch (e) {
      this.messages.add({ severity: 'error', summary: this.translate.instant(ApiError.from(e).code) });
    }
  }
}
