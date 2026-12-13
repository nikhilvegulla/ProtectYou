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

  it('loads the exposure summary with only the filters that have a value', () => {
    let summary: unknown;
    service
      .getExposureSummary({ claimNumber: 'CLM', incidentDateFrom: null, incidentDateTo: '2026-12-31', adjusterId: null })
      .subscribe((value) => (summary = value));

    const request = http.expectOne((r) => r.url === '/api/v1/claims/exposure-summary');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['claimNumber', 'incidentDateTo']);
    expect(request.request.params.get('incidentDateTo')).toBe('2026-12-31');
    const body = {
      currencies: [{ currencyCode: 'GBP', openClaimCount: 3, totalEstimatedLiability: 6000, approvedUnpaidAmount: 1800 }]
    };
    request.flush(body);

    expect(summary).toEqual(body);
  });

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

  it('counts claims per status with one request, sending only the filters that have a value', () => {
    let counts: unknown;

    service
      .getStatusCounts({ claimNumber: 'CLM', incidentDateFrom: '2026-01-01', incidentDateTo: null })
      .subscribe((value) => (counts = value));

    const request = http.expectOne((r) => r.url === '/api/v1/claims/status-counts');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['claimNumber', 'incidentDateFrom']);
    expect(request.request.params.get('claimNumber')).toBe('CLM');
    request.flush({
      totalCount: 360,
      counts: [1, 2, 3, 4, 5, 6, 7, 8].map((status) => ({ status, count: status * 10 }))
    });

    expect(counts).toEqual({
      [ClaimStatus.Submitted]: 10,
      [ClaimStatus.UnderReview]: 20,
      [ClaimStatus.PendingInformation]: 30,
      [ClaimStatus.Approved]: 40,
      [ClaimStatus.PartiallyApproved]: 50,
      [ClaimStatus.Rejected]: 60,
      [ClaimStatus.PartiallySettled]: 70,
      [ClaimStatus.Settled]: 80
    });
  });

  it('treats a missing status as 0 and ignores a status it does not know', () => {
    let counts: unknown;

    service.getStatusCounts({}).subscribe((value) => (counts = value));

    http.expectOne('/api/v1/claims/status-counts').flush({
      totalCount: 5,
      counts: [
        { status: ClaimStatus.UnderReview, count: 3 },
        { status: 99, count: 2 }
      ]
    });

    expect(counts).toEqual({
      [ClaimStatus.Submitted]: 0,
      [ClaimStatus.UnderReview]: 3,
      [ClaimStatus.PendingInformation]: 0,
      [ClaimStatus.Approved]: 0,
      [ClaimStatus.PartiallyApproved]: 0,
      [ClaimStatus.Rejected]: 0,
      [ClaimStatus.PartiallySettled]: 0,
      [ClaimStatus.Settled]: 0
    });
  });

  it('fails the counts when the request fails', () => {
    let failed = false;

    service.getStatusCounts({}).subscribe({ error: () => (failed = true) });

    http
      .expectOne('/api/v1/claims/status-counts')
      .flush({ title: 'Unavailable' }, { status: 503, statusText: 'Service Unavailable' });
    expect(failed).toBeTrue();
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
