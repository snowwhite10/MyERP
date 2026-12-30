import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { DocumentPrintService } from './document-print.service';

/** 列印抬頭：左 Logo、中公司資料、右印章（與列印設定頁 7.51 的預覽相同）；只在列印時顯示。 */
@Component({
  selector: 'erp-print-header',
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (printer.sheet(); as sheet) {
    <div class="letterhead" data-testid="print-header">
      <div class="side">@if (sheet.logo) { <img [src]="sheet.logo" alt="" data-print-image data-testid="print-header-logo" /> }</div>
      <div class="text">
        <strong data-testid="print-header-name" translate="no">{{ sheet.companyName }}</strong>
        @if (sheet.address) { <span data-testid="print-header-address" translate="no">{{ sheet.address }}</span> }
        @if (sheet.phone || sheet.fax) { <span class="contact" data-testid="print-header-contact">
          @if (sheet.phone) { <span>{{ 'common.print.phone' | translate: { value: sheet.phone } }}</span> }
          @if (sheet.fax) { <span>{{ 'common.print.fax' | translate: { value: sheet.fax } }}</span> }</span> }
      </div>
      <div class="side end">@if (sheet.stamp) { <img [src]="sheet.stamp" alt="" data-print-image data-testid="print-header-stamp" /> }</div>
    </div>
    @if (sheet.titleKey) { <h1 data-testid="print-title">{{ sheet.titleKey | translate }}</h1> } }`,
  styles: `:host{display:none}
    @media print{:host{display:block}h1{margin:0 0 4mm;font-size:20px;text-align:center;color:#000}
      .letterhead{display:grid;grid-template-columns:42mm minmax(0,1fr) 42mm;gap:4mm;align-items:center;padding-bottom:4mm;margin-bottom:5mm;border-bottom:1px solid #000;color:#000;background:#fff}
      .text{display:grid;gap:1mm;text-align:center;overflow-wrap:anywhere}.text strong{font-size:18px}
      .contact{display:flex;gap:5mm;justify-content:center;flex-wrap:wrap}
      .side{display:flex}.end{justify-content:flex-end}img{max-width:42mm;max-height:24mm;object-fit:contain}}`,
})
export class PrintHeaderSheet { protected readonly printer = inject(DocumentPrintService); }

/** 列印頁尾備註（採購單、銷售出貨單）；保留換行，只在列印時顯示。 */
@Component({
  selector: 'erp-print-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (printer.sheet()?.footer; as footer) { <p data-testid="print-footer">{{ footer }}</p> }`,
  styles: `:host{display:none}
    @media print{:host{display:block}
      p{margin:6mm 0 0;padding-top:3mm;border-top:1px solid #000;white-space:pre-line;overflow-wrap:anywhere;break-inside:avoid;color:#000;background:#fff}}`,
})
export class PrintFooterSheet { protected readonly printer = inject(DocumentPrintService); }
