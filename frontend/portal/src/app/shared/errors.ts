import { AbstractControl, FormGroup } from '@angular/forms';
import { ApiError } from '../core/api/api';

/** Puts server validation errors (field → codes) on the matching form controls; returns the codes left over. */
export function applyServerErrors(form: FormGroup, error: unknown): string[] {
  const api = ApiError.from(error);
  const leftover: string[] = [];
  for (const [field, codes] of Object.entries(api.errors)) {
    const control: AbstractControl | null = form.get(field);
    if (control) control.setErrors({ server: codes[0] });
    else leftover.push(...codes);
  }
  if (Object.keys(api.errors).length === 0) leftover.push(api.code);
  return leftover;
}

/** The first error of a control as an i18n key: validation.required, validation.email, ... or the server code. */
export function errorKey(control: AbstractControl | null): string | null {
  if (!control || !control.errors || !(control.touched || control.dirty)) return null;
  const errors = control.errors;
  if (errors['server']) return String(errors['server']);
  if (errors['required']) return 'validation.required';
  if (errors['email']) return 'validation.email';
  if (errors['maxlength']) return 'validation.max_length';
  if (errors['min']) return 'validation.min';
  if (errors['max']) return 'validation.range';
  if (errors['pattern']) return 'validation.pattern';
  return 'validation.invalid';
}
