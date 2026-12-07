import { DOCUMENT } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { PrimeNG } from 'primeng/config';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export type Language = 'ar' | 'en';

const STORAGE_KEY = 'skeleton.lang';

const PRIMENG_TEXT: Record<Language, Record<string, unknown>> = {
  ar: {
    dayNames: ['الأحد', 'الإثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'],
    dayNamesShort: ['أحد', 'إثنين', 'ثلاثاء', 'أربعاء', 'خميس', 'جمعة', 'سبت'],
    dayNamesMin: ['ح', 'ن', 'ث', 'ر', 'خ', 'ج', 'س'],
    monthNames: ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'],
    monthNamesShort: ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'],
    today: 'اليوم',
    clear: 'مسح',
    weekHeader: 'أسبوع',
    firstDayOfWeek: 0,
    emptyMessage: 'لا توجد نتائج',
    emptySearchMessage: 'لا توجد نتائج',
    emptyFilterMessage: 'لا توجد نتائج',
    selectionMessage: '{0} عناصر محددة',
    accept: 'نعم',
    reject: 'لا',
    choose: 'اختيار',
    upload: 'رفع',
    cancel: 'إلغاء'
  },
  en: { emptyMessage: 'No results found', emptyFilterMessage: 'No results found', accept: 'Yes', reject: 'No' }
};

/** Arabic / English with RTL / LTR. All styles use logical properties, so only html[dir] has to change. */
@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);
  private readonly primeng = inject(PrimeNG);
  private readonly document = inject(DOCUMENT);

  readonly current = signal<Language>(environment.defaultLanguage);

  async initialize(): Promise<void> {
    let saved: string | null = null;
    try {
      saved = localStorage.getItem(STORAGE_KEY);
    } catch {
      // Storage blocked: use the default language.
    }
    await this.use(saved === 'en' || saved === 'ar' ? saved : environment.defaultLanguage);
  }

  async use(lang: Language): Promise<void> {
    await firstValueFrom(this.translate.use(lang));
    this.current.set(lang);
    this.primeng.setTranslation(PRIMENG_TEXT[lang]);
    const html = this.document.documentElement;
    html.lang = lang;
    html.dir = lang === 'ar' ? 'rtl' : 'ltr';
    try {
      localStorage.setItem(STORAGE_KEY, lang);
    } catch {
      // Not critical.
    }
  }

  toggle(): Promise<void> {
    return this.use(this.current() === 'ar' ? 'en' : 'ar');
  }

  /** Intl locale for numbers and dates (Arabic with Latin digits, the usual choice for business screens). */
  locale(): string {
    return this.current() === 'ar' ? 'ar-SA-u-nu-latn' : 'en-GB';
  }
}
