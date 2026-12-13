import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { ClaimPaymentItemDto } from '../../../models/payment/claim-payment-item.dto';
import { ApiTimestampPipe } from '../../../pipes/api-timestamp.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentStatusLabelPipe } from '../../../pipes/payment-status-label.pipe';

/** A claim's payments, read-only, in the API's order (oldest first). */
@Component({
  selector: 'app-claim-payments-table',
  imports: [DatePipe, ApiTimestampPipe, MoneyPipe, PaymentStatusLabelPipe],
  templateUrl: './claim-payments-table.component.html',
  styleUrl: './claim-payments-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimPaymentsTableComponent {
  readonly payments = input.required<readonly ClaimPaymentItemDto[]>();
  /** ISO 4217 code of the policy; `null` shows plain numbers. */
  readonly currencyCode = input.required<string | null>();
  /** Used in the table caption. */
  readonly claimNumber = input.required<string>();
}
