import { ClaimDocumentItemDto } from './claim-document-item.dto';

/** Progress of one upload: percentages while the file is sent, then the stored document's metadata. */
export type DocumentUploadEvent =
  | { readonly kind: 'progress'; readonly percent: number }
  | { readonly kind: 'uploaded'; readonly document: ClaimDocumentItemDto };
