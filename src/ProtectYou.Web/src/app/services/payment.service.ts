import { HttpHeaders } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { ClaimPaymentHistoryDto } from '../models/payment/claim-payment-history.dto';
import { PaymentStatusUpdateResultDto } from '../models/payment/payment-status-update-result.dto';
import { RecordPaymentRequestDto } from '../models/payment/record-payment-request.dto';
import { RecordPaymentResultDto } from '../models/payment/record-payment-result.dto';
import { UpdatePaymentStatusRequestDto } from '../models/payment/update-payment-status-request.dto';
import { ApiService } from './api.service';

/** Payment endpoints under `/api/v1/claims/{claimId}/payments`. */
@Injectable({ providedIn: 'root' })
export class PaymentService extends ApiService {
  private static readonly idempotencyKeyHeader = 'Idempotency-Key';

  getPayments(claimId: string): Observable<ClaimPaymentHistoryDto> {
    return this.get<ClaimPaymentHistoryDto>(this.paymentsPath(claimId));
  }

  /**
   * Records a payment. The caller creates `idempotencyKey` once per submission (for example with
   * `crypto.randomUUID()`) and sends the same key again when retrying that submission, so a retry never
   * records a second payment.
   */
  recordPayment(
    claimId: string,
    request: RecordPaymentRequestDto,
    idempotencyKey: string
  ): Observable<RecordPaymentResultDto> {
    const headers = new HttpHeaders({ [PaymentService.idempotencyKeyHeader]: idempotencyKey });

    return this.post<RecordPaymentRequestDto, RecordPaymentResultDto>(this.paymentsPath(claimId), request, headers);
  }

  updatePaymentStatus(
    claimId: string,
    paymentId: string,
    request: UpdatePaymentStatusRequestDto
  ): Observable<PaymentStatusUpdateResultDto> {
    return this.post<UpdatePaymentStatusRequestDto, PaymentStatusUpdateResultDto>(
      `${this.paymentsPath(claimId)}/${this.segment(paymentId)}/status`,
      request
    );
  }

  private paymentsPath(claimId: string): string {
    return `claims/${this.segment(claimId)}/payments`;
  }
}
