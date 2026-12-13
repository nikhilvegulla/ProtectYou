import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { ClaimDocumentItemDto } from '../models/document/claim-document-item.dto';
import { DocumentUploadEvent } from '../models/document/document-upload-event.model';
import { DocumentService } from './document.service';

describe('DocumentService', () => {
  const claimId = 'ca000000-0000-0000-0000-000000000003';
  const documentId = 'd0000000-0000-0000-0000-000000000301';
  const stored: ClaimDocumentItemDto = {
    documentId,
    fileName: 'estimate.pdf',
    contentType: 'application/pdf',
    fileSize: 1024,
    uploadedBy: 'ad000000-0000-0000-0000-000000000001',
    uploadedOn: '2026-12-13T10:00:00'
  };
  let service: DocumentService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(DocumentService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('gets the claim\'s documents', () => {
    let documents: readonly ClaimDocumentItemDto[] = [];
    service.getDocuments(claimId).subscribe((result) => (documents = result));

    const request = http.expectOne(`/api/v1/claims/${claimId}/documents`);
    expect(request.request.method).toBe('GET');
    request.flush([stored]);

    expect(documents).toEqual([stored]);
  });

  it('uploads the file as multipart form data in the "file" field and reports progress, then the document', () => {
    const file = new File(['%PDF-1.7'], 'estimate.pdf', { type: 'application/pdf' });
    const events: DocumentUploadEvent[] = [];

    service.uploadDocument(claimId, file).subscribe((event) => events.push(event));

    const request = http.expectOne(`/api/v1/claims/${claimId}/documents`);
    expect(request.request.method).toBe('POST');
    expect(request.request.reportProgress).toBeTrue();
    const body = request.request.body as FormData;
    expect(body instanceof FormData).toBeTrue();
    expect((body.get('file') as File).name).toBe('estimate.pdf');

    request.event({ type: HttpEventType.Sent });
    request.event({ type: HttpEventType.UploadProgress, loaded: 512, total: 1024 });
    request.flush(stored, { status: 201, statusText: 'Created' });

    expect(events).toEqual([
      { kind: 'progress', percent: 50 },
      { kind: 'uploaded', document: stored }
    ]);
  });

  it('downloads the file as a blob', () => {
    let downloaded: Blob | undefined;
    service.downloadDocument(claimId, documentId).subscribe((blob) => (downloaded = blob));

    const request = http.expectOne(`/api/v1/claims/${claimId}/documents/${documentId}/download`);
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    const blob = new Blob(['%PDF-1.7'], { type: 'application/pdf' });
    request.flush(blob);

    expect(downloaded).toBe(blob);
  });
});
