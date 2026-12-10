import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { SupplierService } from '../../modules/md/supplier.service';
import { STATEMENT_STYLES, STATEMENT_TEMPLATE, StatementPageBase, StatementPageConfig } from './statement-page.base';

/** FI AP via the BI facade: Posted payables (Charge) and payment write-off allocations (Allocation); no credits. */
export const SUPPLIER_STATEMENT: StatementPageConfig = {
  kind: 'supplier-statement', testId: 'bi-supplier-statement',
  viewPermissions: ['BI.SUPPLIER_STATEMENT.VIEW', 'AP.STATEMENT.VIEW'], exportPermission: 'BI.SUPPLIER_STATEMENT.EXPORT',
  partners: SupplierService, showCredits: false,
  keys: { title: 'layout.statement.supplier.title', readOnly: 'layout.statement.supplier.readOnly',
    party: 'layout.statement.supplier.party', noParty: 'layout.statement.supplier.noParty',
    choose: 'layout.statement.supplier.choose', required: 'layout.statement.supplier.required',
    notFound: 'layout.statement.supplier.notFound', prompt: 'layout.statement.supplier.prompt',
    charges: 'layout.statement.supplier.charges', allocations: 'layout.statement.supplier.allocations',
    exportDenied: 'layout.statement.supplier.exportDenied',
    kinds: { Charge: 'layout.statement.supplier.kindCharge', Allocation: 'layout.statement.supplier.kindAllocation' } },
};

/** BI Supplier Statement (interface 4.4.1.7.21, REQ_F4117.5.4, WU-FI-009b3): FI's saved AP statement, read-only. */
@Component({
  selector: 'erp-supplier-statement',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: STATEMENT_TEMPLATE,
  styles: STATEMENT_STYLES,
})
export class SupplierStatementPage extends StatementPageBase {
  constructor() { super(SUPPLIER_STATEMENT); }
}
