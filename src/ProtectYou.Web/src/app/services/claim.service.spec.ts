import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { ClaimStatus } from '../models/claim/claim-status.enum';
import { ClaimService } from './claim.service';

describe('ClaimService', () => {
  const claimId = 'ca000000-0000-0000-0000-000000000001';
  const rowVersion = 'AAAAAAAAB9E=';
  let service: ClaimService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(ClaimService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists claims with only the filters that have a value', () => {
    service
      .getClaims({ claimStatus: ClaimStatus.UnderReview, claimNumber: '', adjusterId: null, pageNumber: 2, pageSize: 20 })
      .subscribe();

    const request = http.expectOne((r) => r.url === '/api/v1/claims');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['claimStatus', 'pageNumber', 'pageSize']);
    expect(request.request.params.get('claimStatus')).toBe('2');
    expect(request.request.params.get('pageNumber')).toBe('2');
    request.flush({ items: [], pageNumber: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('gets claim details by encoded ID', () => {
    service.getClaimById('a/b').subscribe();

    const request = http.expectOne('/api/v1/claims/a%2Fb');
    expect(request.request.method).toBe('GET');
    request.flush({});
  });

  it('posts a status change', () => {
    const body = { newStatus: ClaimStatus.PendingInformation, reason: 'Need photos', rowVersion };

    service.updateClaimStatus(claimId, body).subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/status`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush({});
  });

  it('puts the financial assessment', () => {
    const body = { estimatedLiability: 1200, repairerEstimateAmount: null, rowVersion };

    service.updateFinancialAssessment(claimId, body).subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/financial-assessment`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(body);
    request.flush({});
  });

  it('posts an approval', () => {
    const body = { approvedAmount: 1000, reason: null, rowVersion };

    service.approveClaim(claimId, body).subscribe();

    const request = http.expectOne(`/api/v1/claims/${claimId}/approval`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush({});
  });

  it('gets the claim history and returns the response unchanged', () => {
    const history = [
      {
        claimHistoryId: 'h1',
        fieldName: 1,
        oldValue: '1',
        newValue: '2',
        reason: null,
        actionTakenBy: null,
        actionTakenOn: '2026-12-13T10:00:00'
      }
    ];
    let received: unknown;

    service.getClaimHistory(claimId).subscribe((value) => (received = value));

    http.expectOne(`/api/v1/claims/${claimId}/history`).flush(history);
    expect(received).toEqual(history);
  });
});
