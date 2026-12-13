import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { PaymentStatus } from '../models/payment/payment-status.enum';
import { PaymentService } from './payment.service';

describe('PaymentService', () => {
  const claimId = 'ca000000-0000-0000-0000-000000000009';
  const rowVersion = 'AAAAAAAAB9E=';
  let service: PaymentService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(PaymentService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('gets the payment history', () => {
    service.getPayments(claimId).subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/payments`);
    expect(request.request.method).toBe('GET');
    request.flush({ claimId, approvedAmount: null, settledAmount: 0, remainingAmount: null, payments: [] });
  });

  it('records a payment with the caller\'s Idempotency-Key header', () => {
    const body = { amount: 500, paymentReference: 'PAY-1', paymentStatus: PaymentStatus.Pending, rowVersion };

    service.recordPayment(claimId, body, 'key-123').subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/payments`);
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-123');
    expect(request.request.body).toEqual(body);
    request.flush({}, { status: 201, statusText: 'Created' });
  });

  it('posts a payment status change to the payment\'s route', () => {
    const body = { paymentStatus: PaymentStatus.Completed, paymentReference: null, reason: null, rowVersion };

    service.updatePaymentStatus(claimId, 'pay-1', body).subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/payments/pay-1/status`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush({});
  });
});
