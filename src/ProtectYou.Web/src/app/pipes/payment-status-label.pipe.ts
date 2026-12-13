import { Pipe, PipeTransform } from '@angular/core';

import { PaymentStatus } from '../models/payment/payment-status.enum';

const PAYMENT_STATUS_LABELS: Readonly<Record<PaymentStatus, string>> = {
  [PaymentStatus.Pending]: 'Pending',
  [PaymentStatus.Completed]: 'Completed',
  [PaymentStatus.Failed]: 'Failed'
};

/** Display name for a payment status; an unknown value is shown as-is. */
@Pipe({ name: 'paymentStatusLabel' })
export class PaymentStatusLabelPipe implements PipeTransform {
  transform(status: PaymentStatus | null | undefined): string {
    if (status === null || status === undefined) {
      return '';
    }

    return PAYMENT_STATUS_LABELS[status] ?? `Unknown status (${status})`;
  }
}
