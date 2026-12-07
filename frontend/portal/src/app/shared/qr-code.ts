import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';
import qrcode from 'qrcode-generator';

/** QR code as inline SVG, generated in the browser (the TOTP secret never leaves the page to a QR service). */
@Component({
  selector: 'app-qr-code',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="qr" [innerHTML]="svg()"></div>`,
  styles: `.qr { inline-size: 200px; block-size: 200px; background: #fff; padding: .5rem; border-radius: .5rem; } .qr :global(svg) { inline-size: 100%; block-size: 100%; }`
})
export class QrCode {
  private readonly sanitizer = inject(DomSanitizer);
  readonly value = input.required<string>();

  readonly svg = computed(() => {
    const qr = qrcode(0, 'M');
    qr.addData(this.value());
    qr.make();
    return this.sanitizer.bypassSecurityTrustHtml(qr.createSvgTag({ cellSize: 4, margin: 0, scalable: true }));
  });
}
