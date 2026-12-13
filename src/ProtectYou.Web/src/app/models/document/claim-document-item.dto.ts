/** Document metadata shown on a claim (read-only; there is no document API yet). Mirrors the backend `ClaimDocumentItem`. */
export interface ClaimDocumentItemDto {
  readonly documentId: string;
  readonly fileName: string;
  readonly contentType: string;
  readonly fileSize: number;
  readonly uploadedBy: string;
  readonly uploadedOn: string;
}
