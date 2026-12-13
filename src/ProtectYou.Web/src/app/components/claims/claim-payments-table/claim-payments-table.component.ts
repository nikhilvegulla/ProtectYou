import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import { PaymentRowView, PaymentStatusChange } from '../../../models/payment/payment-workflow.model';
import { ApiTimestampPipe } from '../../../pipes/api-timestamp.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentStatusLabelPipe } from '../../../pipes/payment-status-label.pipe';

/**
 * A claim's payments, newest first, as `GET /claims/{id}/payments` returns them. Pending rows offer "Mark completed"
 * and "Mark failed"; completed and failed payments are final, so their rows have no action.
 */
@Component({
  selector: 'app-claim-payments-table',
  imports: [DatePipe, ApiTimestampPipe, MoneyPipe, PaymentStatusLabelPipe],
  templateUrl: './claim-payments-table.component.html',
  styleUrl: './claim-payments-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimPaymentsTableComponent {
  readonly rows = input.required<readonly PaymentRowView[]>();
  /** ISO 4217 code of the policy; `null` shows plain numbers. */
  readonly currencyCode = input.required<string | null>();
  /** Used in the table caption. */
  readonly claimNumber = input.required<string>();
  readonly statusChange = output<PaymentStatusChange>();

  protected readonly PaymentStatus = PaymentStatus;

  protected markCompleted(row: PaymentRowView): void {
    this.statusChange.emit({ payment: row.payment, target: PaymentStatus.Completed });
  }

  protected markFailed(row: PaymentRowView): void {
    this.statusChange.emit({ payment: row.payment, target: PaymentStatus.Failed });
  }
}
