import { HttpEvent, HttpEventType } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { filter, map, Observable } from 'rxjs';

import { ClaimDocumentItemDto } from '../models/document/claim-document-item.dto';
import { DocumentUploadEvent } from '../models/document/document-upload-event.model';
import { ApiService } from './api.service';

/** Document endpoints under `/api/v1/claims/{claimId}/documents`. */
@Injectable({ providedIn: 'root' })
export class DocumentService extends ApiService {
  /** Multipart field name the API binds the file from. */
  private static readonly fileField = 'file';

  /** The claim's documents, newest first. */
  getDocuments(claimId: string): Observable<readonly ClaimDocumentItemDto[]> {
    return this.get<readonly ClaimDocumentItemDto[]>(this.documentsPath(claimId));
  }

  /** Uploads one file as `multipart/form-data`, emitting progress and then the stored document. */
  uploadDocument(claimId: string, file: File): Observable<DocumentUploadEvent> {
    const form = new FormData();
    form.append(DocumentService.fileField, file, file.name);

    return this.postWithProgress<ClaimDocumentItemDto>(this.documentsPath(claimId), form).pipe(
      map((event) => toUploadEvent(event)),
      filter((event): event is DocumentUploadEvent => event !== null)
    );
  }

  /** The document's file. The API checks that the document belongs to the claim. */
  downloadDocument(claimId: string, documentId: string): Observable<Blob> {
    return this.getBlob(`${this.documentsPath(claimId)}/${this.segment(documentId)}/download`);
  }

  private documentsPath(claimId: string): string {
    return `claims/${this.segment(claimId)}/documents`;
  }
}

function toUploadEvent(event: HttpEvent<ClaimDocumentItemDto>): DocumentUploadEvent | null {
  if (event.type === HttpEventType.UploadProgress) {
    const percent = event.total ? Math.round((event.loaded / event.total) * 100) : 0;
    return { kind: 'progress', percent };
  }

  if (event.type === HttpEventType.Response && event.body !== null) {
    return { kind: 'uploaded', document: event.body };
  }

  return null;
}
