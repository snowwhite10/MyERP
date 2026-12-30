import { HttpClient } from '@angular/common/http';
import { DOCUMENT, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { firstValueFrom, timeout } from 'rxjs';
import { CompanyContextService } from '../../core/company/company-context.service';
import { IMAGE_TYPES } from '../images/image-data-url';
import { ErpDialogService } from '../dialogs/dialog.service';

export const PRINT_HEADER_API = '/api/v1/sys/print-header';
const PRINT_HEADER_TIMEOUT_MS = 15_000;

interface PrintHeaderImage { contentType: string; width: number; height: number; content: string; }
/** 後端 `PrintHeaderResponse`（ADR-310）。 */
export interface PrintHeader {
  companyName: string; address: string; postalCode: string; phone: string; fax: string;
  purchaseOrderFooter: string; salesDeliveryFooter: string;
  logo: PrintHeaderImage | null; stamp: PrintHeaderImage | null;
}
/** 單據名稱（`common.print.documents.*`）；採購單與銷售出貨單另有頁尾備註。 */
export type PrintDocument = 'assembly' | 'disassembly' | 'openingStock' | 'otherIssue' | 'otherReceipt' | 'stocktake' | 'transfer'
  | 'requisition' | 'rfq' | 'purchaseOrder' | 'purchaseReceipt' | 'purchaseReturn' | 'salesDelivery';
export interface PrintSheet {
  titleKey: string | null;
  companyName: string; address: string; phone: string; fax: string;
  logo: string | null; stamp: string | null; footer: string;
}
export interface PrintOptions {
  /** 印在抬頭下方的單據名稱；內容已有標題的報表（庫存查詢）不傳。 */
  document?: PrintDocument;
  /** 載入抬頭期間用戶已關閉或改看其他單據時回傳 false，便不列印。 */
  isCurrent?: () => boolean;
  /** 列印視窗關閉、載入失敗或已取消時呼叫一次。 */
  done?: () => void;
}

/** 可直接給 `<img>` 使用的 data URL；類型不符或影像資料損壞時略過圖片（ADR-028：伺服器只檢查檔頭）。 */
async function printableImage(image: PrintHeaderImage | null): Promise<string | null> {
  if (!image || !IMAGE_TYPES.includes(image.contentType)) return null;
  const url = `data:${image.contentType};base64,${image.content}`;
  try {
    const probe = new Image();
    probe.src = url;
    await probe.decode();
    return url;
  } catch { return null; }
}

/**
 * 單據列印（REQ_F4117.16.3、REQ_F4117.17.3、ADR-310）：每次列印都重新讀取目前公司的抬頭，
 * 由主框架的 `erp-print-header`／`erp-print-footer` 顯示，再開啟瀏覽器列印。
 * 讀取失敗時說明原因，不列印沒有抬頭的單據。
 */
@Injectable({ providedIn: 'root' })
export class DocumentPrintService {
  private readonly http = inject(HttpClient);
  private readonly company = inject(CompanyContextService);
  private readonly dialogs = inject(ErpDialogService);
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<PrintSheet | null>(null);
  readonly sheet = this.current.asReadonly();
  private epoch = 0;

  constructor() {
    this.document.defaultView?.addEventListener('afterprint', () => this.current.set(null));
    // 切換公司：取消進行中的列印並清除舊公司的抬頭
    effect(() => { this.company.current(); untracked(() => { this.epoch++; this.current.set(null); }); });
  }

  print(options: PrintOptions = {}): void { void this.run(options); }

  private async run(options: PrintOptions): Promise<void> {
    const epoch = ++this.epoch;
    const active = (): boolean => epoch === this.epoch && (options.isCurrent?.() ?? true);
    try {
      const header = await firstValueFrom(this.http.get<PrintHeader>(PRINT_HEADER_API).pipe(timeout(PRINT_HEADER_TIMEOUT_MS)));
      const [logo, stamp] = await Promise.all([printableImage(header.logo), printableImage(header.stamp)]);
      if (!active()) return;
      this.current.set({
        titleKey: options.document ? `common.print.documents.${options.document}` : null,
        companyName: header.companyName, address: [header.postalCode, header.address].filter(Boolean).join(' '),
        phone: header.phone, fax: header.fax, logo, stamp,
        footer: options.document === 'purchaseOrder' ? header.purchaseOrderFooter
          : options.document === 'salesDelivery' ? header.salesDeliveryFooter : '',
      });
      // 先讓 Angular 畫出單據與抬頭，再等圖片可以顯示
      await new Promise<void>(resolve => setTimeout(resolve));
      const images = Array.from(this.document.querySelectorAll<HTMLImageElement>('img[data-print-image]'));
      await Promise.all(images.map(image => image.decode().catch(() => undefined)));
      if (active()) this.document.defaultView?.print();
    } catch {
      if (active()) this.dialogs.alert('error', { titleKey: 'common.print.failedTitle', contentKey: 'common.print.failedContent' }).subscribe();
    } finally { options.done?.(); }
  }
}
