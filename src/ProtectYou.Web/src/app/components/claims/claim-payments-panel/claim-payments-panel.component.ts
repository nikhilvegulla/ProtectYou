import { ChangeDetectionStrategy, Component, computed, inject, input, output, Signal, viewChild } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { distinctUntilChanged, filter, map, merge, of, Subject, switchMap } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { LoadState, LOADING, toLoadState } from '../../../models/common/load-state.model';
import { ClaimPaymentHistoryDto } from '../../../models/payment/claim-payment-history.dto';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import {
  canChangePaymentStatus,
  completionBlockedReason,
  paymentBlockedReason,
  PaymentRowView,
  PaymentStatusChange
} from '../../../models/payment/payment-workflow.model';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentService } from '../../../services/payment.service';
import { ClaimPaymentStatusActionComponent } from '../claim-payment-status-action/claim-payment-status-action.component';
import { ClaimPaymentsTableComponent } from '../claim-payments-table/claim-payments-table.component';
import { ClaimRecordPaymentActionComponent } from '../claim-record-payment-action/claim-record-payment-action.component';

/**
 * The claim's payments: approved amount, total paid and remaining balance, the payment history and the payment
 * actions. Loads `GET /claims/{id}/payments` and loads it again whenever the claim's row version changes: every
 * payment write changes it, and the page reloads the claim after each action.
 */
@Component({
  selector: 'app-claim-payments-panel',
  imports: [MoneyPipe, ClaimPaymentsTableComponent, ClaimRecordPaymentActionComponent, ClaimPaymentStatusActionComponent],
  templateUrl: './claim-payments-panel.component.html',
  styleUrl: './claim-payments-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimPaymentsPanelComponent {
  private readonly paymentService = inject(PaymentService);
  private readonly retry$ = new Subject<void>();
  private readonly statusAction = viewChild.required(ClaimPaymentStatusActionComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  readonly currencyCode = input.required<string | null>();
  readonly completed = output<string>();
  readonly staleClaim = output<void>();

  /** The first load shows the loading state; later loads keep the current payments until the new ones arrive. */
  protected readonly state: Signal<LoadState<ClaimPaymentHistoryDto>> = toSignal(
    toObservable(this.claim).pipe(
      distinctUntilChanged((previous, current) => previous.rowVersion === current.rowVersion),
      switchMap((claim, index) =>
        merge(of(index === 0), this.retry$.pipe(map(() => true))).pipe(
          switchMap((showLoading) =>
            this.paymentService.getPayments(claim.claimId).pipe(
              toLoadState(),
              filter((state) => showLoading || state.status !== 'loading')
            )
          )
        )
      )
    ),
    { initialValue: LOADING }
  );

  protected readonly history = computed(() => {
    const state = this.state();
    return state.status === 'loaded' ? state.data : null;
  });

  protected readonly loadError = computed(() => {
    const state = this.state();
    return state.status === 'error' ? state.error : null;
  });

  protected readonly loadErrorMessage = computed(() => {
    const error = this.loadError();
    return error === null ? '' : (error.detail ?? error.title);
  });

  protected readonly blockedReason = computed(() =>
    paymentBlockedReason(this.claim().status, this.claim().approvedAmount)
  );

  protected readonly hasPending = computed(
    () => this.history()?.payments.some((payment) => payment.paymentStatus === PaymentStatus.Pending) ?? false
  );

  protected readonly rows = computed<readonly PaymentRowView[]>(() => {
    const claim = this.claim();
    const remaining = claim.paymentSummary.remainingAmount;

    return (this.history()?.payments ?? []).map((payment) => ({
      payment,
      canChange: canChangePaymentStatus(payment.paymentStatus),
      completeBlockedReason: completionBlockedReason(claim.status, claim.approvedAmount, remaining, payment.amount)
    }));
  });

  protected retry(): void {
    this.retry$.next();
  }

  protected changeStatus(change: PaymentStatusChange): void {
    this.statusAction().open(change);
  }
}
