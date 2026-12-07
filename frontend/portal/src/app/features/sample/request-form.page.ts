import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputMaskModule } from 'primeng/inputmask';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { MultiSelectModule } from 'primeng/multiselect';
import { RadioButtonModule } from 'primeng/radiobutton';
import { SelectModule } from 'primeng/select';
import { SelectButtonModule } from 'primeng/selectbutton';
import { SliderModule } from 'primeng/slider';
import { TextareaModule } from 'primeng/textarea';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { RequestCategory, RequestPriority, RequestStatus, ServiceRequestInput } from '../../core/api/models';
import { LanguageService } from '../../core/i18n/language.service';
import { applyServerErrors, errorKey } from '../../shared/errors';
import { CATEGORIES, CHANNELS, PRIORITIES, STATUSES, SampleApi, TAGS } from './sample.api';

/**
 * A complete PrimeNG reactive form: text, textarea with counter, select, select-button, radio group, multi-select, date picker,
 * currency input, slider, toggle with a conditional required field, input mask, checkbox; client validation mirrored by the server
 * (server errors land on the same fields). Works in Arabic (RTL) and English.
 */
@Component({
  selector: 'app-request-form',
  imports: [ReactiveFormsModule, RouterLink, TranslatePipe, ButtonModule, InputTextModule, TextareaModule, SelectModule, SelectButtonModule,
    RadioButtonModule, MultiSelectModule, DatePickerModule, InputNumberModule, SliderModule, ToggleSwitchModule, InputMaskModule, CheckboxModule,
    MessageModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <p-button icon="pi pi-arrow-left" styleClass="flip-rtl" [text]="true" [label]="'common.back' | translate" [routerLink]="id() ? ['/requests', id()] : '/requests'" />
        <h1>{{ (id() ? 'form.editTitle' : 'form.newTitle') | translate }}</h1>
        <p class="muted">{{ 'form.subtitle' | translate }}</p>
      </div>
    </div>

    @if (formError()) {
      <p-message severity="error" [text]="formError()! | translate" styleClass="mb-3" />
    }

    <form [formGroup]="form" (ngSubmit)="save()" class="form-layout" novalidate>
      <section class="app-card">
        <h2 class="section-title"><i class="pi pi-file-edit"></i> {{ 'form.sectionDetails' | translate }}</h2>
        <div class="form-grid">
          <div class="field span-2">
            <label for="title">{{ 'requests.titleField' | translate }} <span class="req">*</span></label>
            <input pInputText id="title" formControlName="title" [invalid]="!!err('title')" maxlength="200" />
            @if (err('title'); as e) { <small class="error-text">{{ e | translate }}</small> }
          </div>

          <div class="field">
            <label for="category">{{ 'requests.category' | translate }} <span class="req">*</span></label>
            <p-select inputId="category" formControlName="category" [options]="categories" optionLabel="label" optionValue="value"
                      [placeholder]="'form.choose' | translate" [invalid]="!!err('category')" [fluid]="true">
              <ng-template #item let-o>{{ o.label | translate }}</ng-template>
              <ng-template #selectedItem let-o>{{ o.label | translate }}</ng-template>
            </p-select>
            @if (err('category'); as e) { <small class="error-text">{{ e | translate }}</small> }
          </div>

          <div class="field">
            <label>{{ 'requests.priority' | translate }} <span class="req">*</span></label>
            <p-selectbutton formControlName="priority" [options]="priorities" optionLabel="label" optionValue="value" [invalid]="!!err('priority')">
              <ng-template #item let-o>{{ o.label | translate }}</ng-template>
            </p-selectbutton>
            @if (err('priority'); as e) { <small class="error-text">{{ e | translate }}</small> }
          </div>

          <div class="field span-2">
            <label for="description">{{ 'requests.description' | translate }}</label>
            <textarea pTextarea id="description" formControlName="description" rows="4" [autoResize]="true" maxlength="4000"></textarea>
            <small class="muted counter">{{ form.controls.description.value?.length ?? 0 }} / 4000</small>
          </div>

          <div class="field span-2">
            <label>{{ 'requests.channel' | translate }}</label>
            <div class="radio-row">
              @for (c of channels; track c) {
                <label class="radio-item">
                  <p-radiobutton formControlName="channel" [value]="c" [inputId]="'ch-' + c" />
                  <span>{{ 'channels.' + c | translate }}</span>
                </label>
              }
            </div>
          </div>

          <div class="field">
            <label for="tags">{{ 'requests.tags' | translate }}</label>
            <p-multiselect inputId="tags" formControlName="tags" [options]="tags" optionLabel="label" optionValue="value" display="chip"
                           [placeholder]="'form.chooseTags' | translate" [selectionLimit]="10" [fluid]="true" [filter]="false">
              <ng-template #item let-o>{{ o.label | translate }}</ng-template>
              <ng-template #selecteditems let-values>
                @for (v of values ?? []; track v) { <span class="chip">{{ 'tags.' + v | translate }}</span> }
                @if (!values?.length) { <span class="muted">{{ 'form.chooseTags' | translate }}</span> }
              </ng-template>
            </p-multiselect>
          </div>

          @if (id()) {
            <div class="field">
              <label for="status">{{ 'requests.status' | translate }}</label>
              <p-select inputId="status" formControlName="status" [options]="statuses" optionLabel="label" optionValue="value" [fluid]="true">
                <ng-template #item let-o>{{ o.label | translate }}</ng-template>
                <ng-template #selectedItem let-o>{{ o.label | translate }}</ng-template>
              </p-select>
            </div>
          }
        </div>
      </section>

      <section class="app-card">
        <h2 class="section-title"><i class="pi pi-calendar"></i> {{ 'form.sectionPlanning' | translate }}</h2>
        <div class="form-grid">
          <div class="field">
            <label for="dueDate">{{ 'requests.dueDate' | translate }}</label>
            <p-datepicker inputId="dueDate" formControlName="dueDate" [showIcon]="true" [minDate]="today" dateFormat="yy-mm-dd" [showButtonBar]="true"
                          [fluid]="true" appendTo="body" />
          </div>

          <div class="field">
            <label for="cost">{{ 'requests.cost' | translate }}</label>
            <p-inputnumber inputId="cost" formControlName="estimatedCost" mode="currency" currency="SAR" [locale]="language.locale()" [min]="0"
                           [invalid]="!!err('estimatedCost')" [fluid]="true" />
            @if (err('estimatedCost'); as e) { <small class="error-text">{{ e | translate }}</small> }
          </div>

          <div class="field span-2">
            <label>{{ 'requests.progress' | translate }}: <strong>{{ form.controls.progress.value }}%</strong></label>
            <p-slider formControlName="progress" [min]="0" [max]="100" [step]="5" class="slider" />
          </div>
        </div>
      </section>

      <section class="app-card">
        <h2 class="section-title"><i class="pi pi-envelope"></i> {{ 'form.sectionContact' | translate }}</h2>
        <div class="form-grid">
          <div class="field span-2 inline">
            <p-toggleswitch formControlName="notifyByEmail" inputId="notify" />
            <label for="notify">{{ 'requests.notify' | translate }}</label>
          </div>
          <div class="field">
            <label for="email">{{ 'requests.contactEmail' | translate }} @if (form.controls.notifyByEmail.value) { <span class="req">*</span> }</label>
            <input pInputText id="email" type="email" dir="ltr" formControlName="contactEmail" [invalid]="!!err('contactEmail')" />
            @if (err('contactEmail'); as e) { <small class="error-text">{{ e | translate }}</small> }
          </div>
          <div class="field">
            <label for="phone">{{ 'requests.contactPhone' | translate }}</label>
            <p-inputmask inputId="phone" formControlName="contactPhone" mask="+999 99 999 9999" placeholder="+966 5x xxx xxxx" dir="ltr" [fluid]="true" />
          </div>
          <div class="field span-2 inline">
            <p-checkbox formControlName="confirm" [binary]="true" inputId="confirm" />
            <label for="confirm">{{ 'form.confirm' | translate }} <span class="req">*</span></label>
          </div>
          @if (err('confirm')) { <small class="error-text span-2">{{ 'form.confirmRequired' | translate }}</small> }
        </div>
      </section>

      <div class="form-actions">
        <p-button type="button" [label]="'common.cancel' | translate" severity="secondary" [text]="true" [routerLink]="id() ? ['/requests', id()] : '/requests'" />
        <p-button type="button" [label]="'form.reset' | translate" severity="secondary" [outlined]="true" (onClick)="reset()" />
        <p-button type="submit" [label]="'common.save' | translate" icon="pi pi-check" [loading]="saving()" />
      </div>
    </form>
  `
})
export class RequestFormPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(SampleApi);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly language = inject(LanguageService);

  /** Route parameter (edit mode); empty for a new request. */
  readonly id = input<string>();

  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly today = new Date();
  protected readonly categories = CATEGORIES.map(v => ({ value: v, label: `enums.category.${v}` }));
  protected readonly priorities = PRIORITIES.map(v => ({ value: v, label: `enums.priority.${v}` }));
  protected readonly statuses = STATUSES.map(v => ({ value: v, label: `enums.status.${v}` }));
  protected readonly tags = TAGS.map(v => ({ value: v, label: `tags.${v}` }));
  protected readonly channels = CHANNELS;

  protected readonly form = this.fb.group({
    title: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    description: this.fb.control<string | null>(null, Validators.maxLength(4000)),
    category: this.fb.control<RequestCategory | null>(null, Validators.required),
    priority: this.fb.control<RequestPriority | null>('Medium', Validators.required),
    status: this.fb.control<RequestStatus | null>('Submitted'),
    channel: this.fb.control<string | null>('portal'),
    tags: this.fb.nonNullable.control<string[]>([]),
    dueDate: this.fb.control<Date | null>(null),
    estimatedCost: this.fb.control<number | null>(null, Validators.min(0)),
    progress: this.fb.nonNullable.control(0),
    notifyByEmail: this.fb.nonNullable.control(false),
    contactEmail: this.fb.control<string | null>(null, Validators.email),
    contactPhone: this.fb.control<string | null>(null),
    confirm: this.fb.nonNullable.control(false, Validators.requiredTrue)
  });

  async ngOnInit(): Promise<void> {
    // The e-mail becomes required when notifications are on (same rule as the server).
    this.form.controls.notifyByEmail.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(on => {
      const email = this.form.controls.contactEmail;
      email.setValidators(on ? [Validators.required, Validators.email] : [Validators.email]);
      email.updateValueAndValidity();
    });

    const id = this.id();
    if (!id) return;
    const r = await this.api.get(id);
    this.form.patchValue({ ...r, dueDate: r.dueDate ? new Date(r.dueDate) : null, confirm: true });
  }

  protected err(name: string): string | null {
    return errorKey(this.form.get(name));
  }

  protected reset(): void {
    this.form.reset();
    this.formError.set(null);
  }

  protected async save(): Promise<void> {
    this.formError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.formError.set('form.fixErrors');
      return;
    }

    const v = this.form.getRawValue();
    const input: ServiceRequestInput = {
      title: v.title, description: v.description, category: v.category, priority: v.priority, status: this.id() ? v.status : null,
      channel: v.channel, tags: v.tags, dueDate: v.dueDate ? toIsoDate(v.dueDate) : null, estimatedCost: v.estimatedCost, progress: v.progress,
      notifyByEmail: v.notifyByEmail, contactEmail: v.contactEmail || null, contactPhone: v.contactPhone || null
    };
    this.saving.set(true);
    try {
      const id = this.id();
      const saved = id ? await this.api.update(id, input) : await this.api.create(input);
      this.messages.add({ severity: 'success', summary: this.translate.instant('form.saved', { reference: saved.reference }) });
      await this.router.navigate(['/requests', saved.id]);
    } catch (e) {
      const leftover = applyServerErrors(this.form, e);
      this.form.markAllAsTouched();
      this.formError.set(leftover[0] ?? 'form.fixErrors');
    } finally {
      this.saving.set(false);
    }
  }
}

/** Local calendar date as yyyy-MM-dd (no time-zone shift). */
function toIsoDate(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
