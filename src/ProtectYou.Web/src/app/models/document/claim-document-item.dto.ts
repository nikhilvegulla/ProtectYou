/** Metadata of a document attached to a claim. Mirrors the backend `ClaimDocumentItem`; storage details are never sent. */
export interface ClaimDocumentItemDto {
  readonly documentId: string;
  readonly fileName: string;
  readonly contentType: string;
  readonly fileSize: number;
  readonly uploadedBy: string;
  readonly uploadedOn: string;
}
