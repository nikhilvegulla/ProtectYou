import { HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { ApproveClaimRequestDto } from '../models/claim/approve-claim-request.dto';
import { ClaimApprovalResultDto } from '../models/claim/claim-approval-result.dto';
import { ClaimDetailsDto } from '../models/claim/claim-details.dto';
import { ClaimFinancialAssessmentResultDto } from '../models/claim/claim-financial-assessment-result.dto';
import { ClaimHistoryItemDto } from '../models/claim/claim-history-item.dto';
import { ClaimListItemDto } from '../models/claim/claim-list-item.dto';
import { ClaimListQueryDto } from '../models/claim/claim-list-query.dto';
import { ClaimStatusUpdateResultDto } from '../models/claim/claim-status-update-result.dto';
import { UpdateClaimStatusRequestDto } from '../models/claim/update-claim-status-request.dto';
import { UpdateFinancialAssessmentRequestDto } from '../models/claim/update-financial-assessment-request.dto';
import { PagedResultDto } from '../models/common/paged-result.dto';
import { ApiService } from './api.service';

/** Claim endpoints under `/api/v1/claims`: list, details, status, financial assessment, approval and history. */
@Injectable({ providedIn: 'root' })
export class ClaimService extends ApiService {
  private readonly resource = 'claims';

  getClaims(query: ClaimListQueryDto): Observable<PagedResultDto<ClaimListItemDto>> {
    return this.get<PagedResultDto<ClaimListItemDto>>(this.resource, this.toParams(query));
  }

  getClaimById(claimId: string): Observable<ClaimDetailsDto> {
    return this.get<ClaimDetailsDto>(this.claimPath(claimId));
  }

  updateClaimStatus(claimId: string, request: UpdateClaimStatusRequestDto): Observable<ClaimStatusUpdateResultDto> {
    return this.post<UpdateClaimStatusRequestDto, ClaimStatusUpdateResultDto>(
      `${this.claimPath(claimId)}/status`,
      request
    );
  }

  updateFinancialAssessment(
    claimId: string,
    request: UpdateFinancialAssessmentRequestDto
  ): Observable<ClaimFinancialAssessmentResultDto> {
    return this.put<UpdateFinancialAssessmentRequestDto, ClaimFinancialAssessmentResultDto>(
      `${this.claimPath(claimId)}/financial-assessment`,
      request
    );
  }

  approveClaim(claimId: string, request: ApproveClaimRequestDto): Observable<ClaimApprovalResultDto> {
    return this.post<ApproveClaimRequestDto, ClaimApprovalResultDto>(`${this.claimPath(claimId)}/approval`, request);
  }

  getClaimHistory(claimId: string): Observable<readonly ClaimHistoryItemDto[]> {
    return this.get<readonly ClaimHistoryItemDto[]>(`${this.claimPath(claimId)}/history`);
  }

  private claimPath(claimId: string): string {
    return `${this.resource}/${this.segment(claimId)}`;
  }

  /** Sends only the filters that have a value; empty strings are treated as "no filter". */
  private toParams(query: ClaimListQueryDto): HttpParams {
    let params = new HttpParams();

    for (const [name, value] of Object.entries(query)) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(name, String(value));
      }
    }

    return params;
  }
}
