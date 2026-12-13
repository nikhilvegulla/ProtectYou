import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, Signal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { distinctUntilChanged, filter, map, merge, of, Subject, switchMap } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { canApproveClaim, canAssessClaim } from '../../../models/claim/claim-workflow.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { LoadState, LOADING, toLoadState } from '../../../models/common/load-state.model';
import { PolicyStatus } from '../../../models/policy/policy-status.enum';
import { ApiTimestampPipe } from '../../../pipes/api-timestamp.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { ClaimService } from '../../../services/claim.service';
import { ClaimApprovalActionComponent } from '../claim-approval-action/claim-approval-action.component';
import { ClaimAssessmentActionComponent } from '../claim-assessment-action/claim-assessment-action.component';
import { ClaimDocumentsPanelComponent } from '../claim-documents-panel/claim-documents-panel.component';
import { ClaimPaymentsPanelComponent } from '../claim-payments-panel/claim-payments-panel.component';
import { ClaimHistoryTimelineComponent } from '../claim-history-timeline/claim-history-timeline.component';
import { ClaimStatusActionComponent } from '../claim-status-action/claim-status-action.component';
import { ClaimStatusBadgeComponent } from '../claim-status-badge/claim-status-badge.component';
import { PageNoticeComponent, PageNoticeTone } from '../../shared/page-notice/page-notice.component';

const APP_TITLE = 'ProtectYou Claims Workbench';

const POLICY_STATUS_LABELS: Readonly<Record<PolicyStatus, string>> = {
  [PolicyStatus.Active]: 'Active',
  [PolicyStatus.Expired]: 'Expired',
  [PolicyStatus.Cancelled]: 'Cancelled'
};

/** How a reload shows: `load` shows the loading state; `refresh` keeps the current claim until the new one arrives. */
type LoadMode = 'load' | 'refresh';

/** A message after a workflow action. */
interface PageNotice {
  readonly tone: PageNoticeTone;
  readonly text: string;
}

/**
 * One claim for the adjuster: overview, people and policy, financial summary, history and documents.
 * Workflow actions (status, assessment, approval, payments) and documents live in their own components.
 */
@Component({
  selector: 'app-claim-details-page',
  imports: [
    RouterLink,
    DatePipe,
    ApiTimestampPipe,
    MoneyPipe,
    ClaimStatusBadgeComponent,
    ClaimHistoryTimelineComponent,
    ClaimStatusActionComponent,
    ClaimAssessmentActionComponent,
    ClaimApprovalActionComponent,
    PageNoticeComponent,
    ClaimPaymentsPanelComponent,
    ClaimDocumentsPanelComponent
  ],
  templateUrl: './claim-details-page.component.html',
  styleUrl: './claim-details-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimDetailsPageComponent {
  private readonly claimService = inject(ClaimService);
  private readonly route = inject(ActivatedRoute);
  private readonly title = inject(Title);
  private readonly reload$ = new Subject<LoadMode>();

  /**
   * The claim for the ID in the URL; navigating to another claim cancels the previous request. After a workflow
   * action the claim is refreshed in place (no loading state), so the page does not jump back to a skeleton.
   */
  protected readonly state: Signal<LoadState<ClaimDetailsDto>> = toSignal(
    this.route.paramMap.pipe(
      map((params) => params.get('claimId') ?? ''),
      distinctUntilChanged(),
      switchMap((claimId) =>
        merge(of<LoadMode>('load'), this.reload$).pipe(
          switchMap((mode) =>
            this.claimService.getClaimById(claimId).pipe(
              toLoadState(),
              filter((state) => mode === 'load' || state.status !== 'loading')
            )
          )
        )
      )
    ),
    { initialValue: LOADING }
  );

  /** The latest workflow result, shown above the sections until the next action. */
  protected readonly notice = signal<PageNotice | null>(null);

  protected readonly claim = computed(() => {
    const state = this.state();
    return state.status === 'loaded' ? state.data : null;
  });

  /** `404`, or `400` for an ID that is not a GUID: either way there is no such claim to show. */
  protected readonly notFound = computed(() => {
    const state = this.state();
    return (
      state.status === 'error' &&
      (state.error.code === ApiErrorCode.ClaimNotFound || state.error.status === 404 || state.error.status === 400)
    );
  });

  protected readonly loadError = computed(() => {
    const state = this.state();
    return state.status === 'error' && !this.notFound() ? state.error : null;
  });

  /** Every amount on the claim is in the policy's currency; `null` shows plain numbers rather than guessing. */
  protected readonly currencyCode = computed(() => this.claim()?.policy?.currencyCode ?? null);

  protected readonly policyStatusLabel = computed(() => {
    const status = this.claim()?.policy?.policyStatus;
    return status === undefined ? '' : (POLICY_STATUS_LABELS[status] ?? `Unknown (${status})`);
  });

  /** Why no financial action is offered, when that is worth explaining. */
  protected readonly financialHint = computed(() => {
    const claim = this.claim();

    if (claim === null || canAssessClaim(claim.status) || canApproveClaim(claim.status, claim.estimatedLiability)) {
      return claim !== null && claim.status === ClaimStatus.UnderReview && claim.estimatedLiability <= 0
        ? 'Record an estimated liability before approving this claim.'
        : null;
    }

    return claim.status === ClaimStatus.Submitted
      ? 'Move the claim to Under review to assess or approve it.'
      : null;
  });

  protected readonly participants = computed(() => {
    const claim = this.claim();
    return { claimant: claim?.claimant ?? null, adjuster: claim?.adjuster ?? null };
  });

  /** Announced to screen readers when the state changes. */
  protected readonly announcement = computed(() => {
    const state = this.state();

    if (state.status === 'loading') {
      return 'Loading claim.';
    }

    if (state.status === 'loaded') {
      return `Claim ${state.data.claimNumber} loaded.`;
    }

    return this.notFound() ? 'Claim not found.' : 'The claim could not be loaded.';
  });

  constructor() {
    effect(() => {
      const claim = this.claim();

      if (claim !== null) {
        this.title.setTitle(`${claim.claimNumber} | ${APP_TITLE}`);
      }
    });
  }

  protected retry(): void {
    this.reload$.next('load');
  }

  /** A workflow action succeeded: show its message and refresh the claim, whose row version has changed. */
  protected onActionCompleted(message: string): void {
    this.notice.set({ tone: 'success', text: message });
    this.reload$.next('refresh');
  }

  /** The claim changed on the server; reload it so the adjuster acts on current data. */
  protected onStaleClaim(): void {
    this.notice.set({
      tone: 'warning',
      text: 'This claim was changed by someone else. It has been reloaded; check it and try again.'
    });
    this.reload$.next('refresh');
  }

  protected dismissNotice(): void {
    this.notice.set(null);
  }
}
