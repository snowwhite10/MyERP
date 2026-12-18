import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzTableModule } from 'ng-zorro-antd/table';
import { CustomerService } from '../../modules/md/customer.service';
import { STATEMENT_STYLES, STATEMENT_TEMPLATE, StatementPageBase, StatementPageConfig } from './statement-page.base';

export { statementCutoff, statementRangeDays } from './statement-page.base';

/** FI AR via the BI facade: Posted receivables (Charge), credit notes (Credit) and collections applied (Allocation). */
export const CLIENT_STATEMENT: StatementPageConfig = {
  kind: 'client-statement', testId: 'bi-client-statement',
  viewPermissions: ['BI.CLIENT_STATEMENT.VIEW', 'AR.STATEMENT.VIEW'], exportPermission: 'BI.CLIENT_STATEMENT.EXPORT',
  partners: CustomerService, showCredits: true,
  keys: { title: 'layout.statement.clientTitle', readOnly: 'layout.statement.readOnly', party: 'layout.statement.customer',
    noParty: 'layout.statement.noCustomer', choose: 'layout.statement.chooseCustomer',
    required: 'layout.statement.customerRequired', notFound: 'layout.statement.customerNotFound',
    prompt: 'layout.statement.prompt', charges: 'layout.statement.charges', allocations: 'layout.statement.allocations',
    exportDenied: 'layout.statement.exportDenied',
    kinds: { Charge: 'layout.statement.kind.charge', Credit: 'layout.statement.kind.credit',
      Allocation: 'layout.statement.kind.allocation' } },
};

/** BI Client Statement (interface 4.4.1.7.20, REQ_F4117.5.4, WU-FI-009b2): FI's saved statement, read-only. */
@Component({
  selector: 'erp-client-statement',
  imports: [FormsModule, TranslatePipe, NzAlertModule, NzButtonModule, NzTableModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: STATEMENT_TEMPLATE,
  styles: STATEMENT_STYLES,
})
export class ClientStatementPage extends StatementPageBase {
  constructor() { super(CLIENT_STATEMENT); }
}
