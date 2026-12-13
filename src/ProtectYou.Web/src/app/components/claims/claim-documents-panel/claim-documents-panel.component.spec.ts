import { HttpEventType, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimParticipants } from '../../../models/claim/claim-participants.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimDocumentItemDto } from '../../../models/document/claim-document-item.dto';
import { ClaimDocumentsPanelComponent } from './claim-documents-panel.component';

const DOCUMENTS_URL = `/api/v1/claims/${TEST_CLAIM_ID}/documents`;
const ADJUSTER_ID = 'ad000000-0000-0000-0000-000000000001';

const PARTICIPANTS: ClaimParticipants = {
  claimant: null,
  adjuster: { userId: ADJUSTER_ID, name: 'Priya Raman', email: 'priya@protectyou.example' }
};

function documentItem(id: string, fileName: string, contentType: string, fileSize: number): ClaimDocumentItemDto {
  return { documentId: id, fileName, contentType, fileSize, uploadedBy: ADJUSTER_ID, uploadedOn: '2026-12-13T09:30:00' };
}

const ESTIMATE = documentItem('d0000000-0000-0000-0000-000000000001', 'repair-estimate.pdf', 'application/pdf', 154_214);
const PHOTO = documentItem('d0000000-0000-0000-0000-000000000002', 'damage.png', 'image/png', 2048);

describe('ClaimDocumentsPanelComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function create(documents: readonly ClaimDocumentItemDto[] | null = [ESTIMATE]): ComponentFixture<ClaimDocumentsPanelComponent> {
    const fixture = TestBed.createComponent(ClaimDocumentsPanelComponent);
    fixture.componentRef.setInput('claimId', TEST_CLAIM_ID);
    fixture.componentRef.setInput('participants', PARTICIPANTS);
    fixture.detectChanges();

    if (documents !== null) {
      http.expectOne(DOCUMENTS_URL).flush(documents);
      fixture.detectChanges();
    }

    return fixture;
  }

  function element(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function fileInput(fixture: ComponentFixture<unknown>): HTMLInputElement {
    return element(fixture).querySelector('input[type="file"]') as HTMLInputElement;
  }

  function uploadButton(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return Array.from(element(fixture).querySelectorAll<HTMLButtonElement>('button')).find((button) =>
      button.textContent?.trim().startsWith('Upload')
    ) as HTMLButtonElement;
  }

  /** Puts a file in the input as the browser does, then fires `change`. */
  function select(fixture: ComponentFixture<unknown>, file: File): void {
    const transfer = new DataTransfer();
    transfer.items.add(file);
    fileInput(fixture).files = transfer.files;
    fileInput(fixture).dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  function pdf(name = 'estimate.pdf', content = '%PDF-1.7'): File {
    return new File([content], name, { type: 'application/pdf' });
  }

  it('shows a loading state, then each document with its type, size, upload date and uploader', () => {
    const fixture = create(null);
    expect(element(fixture).textContent).toContain('Loading documents…');

    http.expectOne(DOCUMENTS_URL).flush([PHOTO, ESTIMATE]);
    fixture.detectChanges();

    const items = element(fixture).querySelectorAll('.documents li');
    expect(items.length).toBe(2);
    expect(items[0].textContent).toContain('damage.png');
    expect(items[0].textContent).toContain('PNG image · 2.0 KB');
    expect(items[1].textContent).toContain('repair-estimate.pdf');
    expect(items[1].textContent).toContain('PDF · 150.6 KB');
    expect(items[1].textContent).toContain('Uploaded 13 Dec 2026');
    expect(items[1].textContent).toContain('by Priya Raman (adjuster)');
    expect(items[1].querySelector('button')?.getAttribute('aria-label')).toBe('Download repair-estimate.pdf');
  });

  it('shows an empty state when the claim has no documents', () => {
    const fixture = create([]);

    expect(element(fixture).textContent).toContain('No documents are attached to this claim.');
    expect(element(fixture).querySelector('.documents')).toBeNull();
  });

  it('shows an error with a retry when the list cannot be loaded', () => {
    const fixture = create(null);
    http.expectOne(DOCUMENTS_URL).flush(problem(503, 'The database is busy.'), { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();

    expect(element(fixture).querySelector('[role="alert"]')?.textContent).toContain('The documents could not be loaded.');

    (element(fixture).querySelector('.error button') as HTMLButtonElement).click();
    fixture.detectChanges();
    http.expectOne(DOCUMENTS_URL).flush([ESTIMATE]);
    fixture.detectChanges();

    expect(element(fixture).textContent).toContain('repair-estimate.pdf');
  });

  it('shows the allowed types and size limit, and only accepts those types in the picker', () => {
    const fixture = create();

    expect(element(fixture).textContent).toContain('PDF, JPG or PNG, up to 10 MB.');
    expect(fileInput(fixture).accept).toBe('.pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png');
    expect(uploadButton(fixture).disabled).toBeTrue();
  });

  it('shows the selected file and enables Upload for a valid file', () => {
    const fixture = create();

    select(fixture, pdf('estimate.pdf', 'x'.repeat(2048)));

    expect(element(fixture).querySelector('[data-testid="selected-file"]')?.textContent).toContain('estimate.pdf');
    expect(element(fixture).querySelector('[data-testid="selected-file"]')?.textContent).toContain('2.0 KB');
    expect(uploadButton(fixture).disabled).toBeFalse();
    expect(fileInput(fixture).getAttribute('aria-invalid')).toBe('false');
  });

  it('rejects an unsupported type, an empty file and a file over 10 MB before uploading', () => {
    const fixture = create();

    select(fixture, new File(['text'], 'notes.txt', { type: 'text/plain' }));
    expect(element(fixture).querySelector('#document-file-error')?.textContent).toBe('Only PDF, JPG and PNG files can be uploaded.');
    expect(uploadButton(fixture).disabled).toBeTrue();
    expect(fileInput(fixture).getAttribute('aria-invalid')).toBe('true');

    select(fixture, new File([], 'empty.pdf', { type: 'application/pdf' }));
    expect(element(fixture).querySelector('#document-file-error')?.textContent).toBe('The file is empty.');

    select(fixture, new File([new Uint8Array(11 * 1024 * 1024)], 'large.png', { type: 'image/png' }));
    expect(element(fixture).querySelector('#document-file-error')?.textContent).toBe('The file is 11.0 MB; the limit is 10 MB.');
    expect(uploadButton(fixture).disabled).toBeTrue();
  });

  it('uploads, shows progress, then confirms and refreshes the list', () => {
    const fixture = create();
    select(fixture, pdf());

    uploadButton(fixture).click();
    fixture.detectChanges();
    const upload = http.expectOne({ method: 'POST', url: DOCUMENTS_URL });
    expect(((upload.request.body as FormData).get('file') as File).name).toBe('estimate.pdf');
    expect(uploadButton(fixture).textContent?.trim()).toBe('Uploading…');
    expect(fileInput(fixture).disabled).toBeTrue();

    upload.event({ type: HttpEventType.UploadProgress, loaded: 40, total: 100 });
    fixture.detectChanges();
    expect(element(fixture).querySelector('progress')?.value).toBe(40);
    expect(element(fixture).textContent).toContain('40%');

    const uploaded = documentItem('d0000000-0000-0000-0000-000000000003', 'estimate.pdf', 'application/pdf', 8);
    upload.flush(uploaded, { status: 201, statusText: 'Created' });
    fixture.detectChanges();

    expect(element(fixture).querySelector('app-page-notice')?.textContent).toContain('estimate.pdf was uploaded.');
    expect(element(fixture).querySelector('[data-testid="selected-file"]')).toBeNull();
    expect(fileInput(fixture).value).toBe('');
    // The list stays visible while it reloads, then shows the new document.
    expect(element(fixture).textContent).toContain('repair-estimate.pdf');
    http.expectOne({ method: 'GET', url: DOCUMENTS_URL }).flush([uploaded, ESTIMATE]);
    fixture.detectChanges();

    expect(element(fixture).querySelectorAll('.documents li').length).toBe(2);
  });

  it('shows the API\'s file error when the upload is rejected, and keeps the file selected for another try', () => {
    const fixture = create();
    select(fixture, pdf());

    uploadButton(fixture).click();
    http.expectOne({ method: 'POST', url: DOCUMENTS_URL }).flush(
      problem(400, 'One or more validation errors occurred.', {
        errors: { file: ["The file's content is not a valid PDF, although its name says it is."] }
      }),
      { status: 400, statusText: 'Bad Request' }
    );
    fixture.detectChanges();

    const alert = element(fixture).querySelector('.upload [role="alert"]');
    expect(alert?.textContent).toContain('The document was not uploaded.');
    expect(alert?.textContent).toContain("The file's content is not a valid PDF, although its name says it is.");
    expect(element(fixture).querySelector('[data-testid="selected-file"]')).not.toBeNull();
    expect(uploadButton(fixture).disabled).toBeFalse();
  });

  it('shows the problem detail when the claim no longer exists', () => {
    const fixture = create();
    select(fixture, pdf());

    uploadButton(fixture).click();
    http.expectOne({ method: 'POST', url: DOCUMENTS_URL }).flush(
      problem(404, 'Claim not found.', { code: ApiErrorCode.ClaimNotFound, detail: 'No claim exists with this ID.' }),
      { status: 404, statusText: 'Not Found' }
    );
    fixture.detectChanges();

    expect(element(fixture).querySelector('.upload [role="alert"]')?.textContent).toContain('No claim exists with this ID.');
  });

  it('downloads a document under its original name', () => {
    const fixture = create();
    const createObjectUrl = spyOn(URL, 'createObjectURL').and.returnValue('blob:test');
    const revokeObjectUrl = spyOn(URL, 'revokeObjectURL');
    let savedAs = '';
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) {
      savedAs = this.download;
    });

    (element(fixture).querySelector('.documents button') as HTMLButtonElement).click();
    fixture.detectChanges();
    const download = http.expectOne(`${DOCUMENTS_URL}/${ESTIMATE.documentId}/download`);
    expect(element(fixture).querySelector('.documents button')?.textContent?.trim()).toBe('Downloading…');
    const blob = new Blob(['%PDF-1.7'], { type: 'application/pdf' });
    download.flush(blob);
    fixture.detectChanges();

    expect(createObjectUrl).toHaveBeenCalledWith(blob);
    expect(savedAs).toBe('repair-estimate.pdf');
    expect(revokeObjectUrl).toHaveBeenCalledWith('blob:test');
    expect(element(fixture).querySelector('.documents button')?.textContent?.trim()).toBe('Download');
  });

  it('explains a download whose file is missing from storage', async () => {
    const fixture = create();

    (element(fixture).querySelector('.documents button') as HTMLButtonElement).click();
    http.expectOne(`${DOCUMENTS_URL}/${ESTIMATE.documentId}/download`).flush(
      new Blob([JSON.stringify(problem(404, "The document's file is not available.", { code: ApiErrorCode.DocumentFileMissing }))], {
        type: 'application/problem+json'
      }),
      { status: 404, statusText: 'Not Found' }
    );
    // The interceptor reads the error body (a Blob) asynchronously.
    for (let attempt = 0; attempt < 20 && element(fixture).querySelector('app-page-notice') === null; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 10));
      fixture.detectChanges();
    }

    expect(element(fixture).querySelector('app-page-notice')?.textContent).toContain(
      'repair-estimate.pdf could not be downloaded. Its file is not in document storage.'
    );
  });
});
