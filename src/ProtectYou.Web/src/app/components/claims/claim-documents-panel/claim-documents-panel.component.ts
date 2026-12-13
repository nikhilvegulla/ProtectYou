import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  Signal,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { filter, map, merge, of, Subject, switchMap } from 'rxjs';

import { ClaimParticipants, describeClaimUser } from '../../../models/claim/claim-participants.model';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { LoadState, LOADING, toLoadState } from '../../../models/common/load-state.model';
import { ClaimDocumentItemDto } from '../../../models/document/claim-document-item.dto';
import {
  DOCUMENT_ACCEPT,
  DOCUMENT_LIMITS_LABEL,
  documentFileError,
  documentTypeLabel,
  formatFileSize
} from '../../../models/document/document-file.model';
import { ApiTimestampPipe } from '../../../pipes/api-timestamp.pipe';
import { DocumentService } from '../../../services/document.service';
import { PageNoticeComponent, PageNoticeTone } from '../../shared/page-notice/page-notice.component';

/** A document row as the panel shows it. */
interface DocumentView {
  readonly documentId: string;
  readonly fileName: string;
  readonly typeLabel: string;
  readonly sizeLabel: string;
  readonly uploadedBy: string;
  readonly uploadedOn: string;
}

interface PanelNotice {
  readonly tone: PageNoticeTone;
  readonly text: string;
}

/** Whether the list load shows the loading state (`true`) or keeps the current list until the new one arrives. */
type ShowLoading = boolean;

/**
 * The claim's documents: upload (PDF, JPG or PNG up to 10 MB) and the list with downloads. Loads
 * `GET /claims/{id}/documents` and loads it again after each upload. Documents are never edited or deleted.
 */
@Component({
  selector: 'app-claim-documents-panel',
  imports: [DatePipe, ApiTimestampPipe, PageNoticeComponent],
  templateUrl: './claim-documents-panel.component.html',
  styleUrl: './claim-documents-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimDocumentsPanelComponent {
  private readonly documentService = inject(DocumentService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reload$ = new Subject<ShowLoading>();
  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');

  readonly claimId = input.required<string>();
  readonly participants = input.required<ClaimParticipants>();

  protected readonly accept = DOCUMENT_ACCEPT;
  protected readonly limitsLabel = DOCUMENT_LIMITS_LABEL;

  protected readonly selectedFile = signal<File | null>(null);
  /** Upload progress in percent while uploading; `null` otherwise. */
  protected readonly uploadPercent = signal<number | null>(null);
  protected readonly uploadError = signal<ApiError | null>(null);
  protected readonly notice = signal<PanelNotice | null>(null);
  protected readonly downloadingId = signal<string | null>(null);

  protected readonly state: Signal<LoadState<readonly ClaimDocumentItemDto[]>> = toSignal(
    toObservable(this.claimId).pipe(
      switchMap((claimId) =>
        merge(of<ShowLoading>(true), this.reload$).pipe(
          switchMap((showLoading) =>
            this.documentService.getDocuments(claimId).pipe(
              toLoadState(),
              filter((state) => showLoading || state.status !== 'loading')
            )
          )
        )
      )
    ),
    { initialValue: LOADING }
  );

  protected readonly documents = computed<readonly DocumentView[] | null>(() => {
    const state = this.state();

    if (state.status !== 'loaded') {
      return null;
    }

    const participants = this.participants();
    return state.data.map((document) => ({
      documentId: document.documentId,
      fileName: document.fileName,
      typeLabel: documentTypeLabel(document.contentType),
      sizeLabel: formatFileSize(document.fileSize),
      uploadedBy: describeClaimUser(document.uploadedBy, participants),
      uploadedOn: document.uploadedOn
    }));
  });

  protected readonly loadErrorMessage = computed(() => {
    const state = this.state();
    return state.status === 'error' ? (state.error.detail ?? state.error.title) : null;
  });

  protected readonly uploading = computed(() => this.uploadPercent() !== null);

  /** The browser-side check of the selected file; the API repeats it and also checks the content. */
  protected readonly fileError = computed(() => {
    const file = this.selectedFile();
    return file === null ? null : documentFileError(file);
  });

  protected readonly selectedSize = computed(() => {
    const file = this.selectedFile();
    return file === null ? '' : formatFileSize(file.size);
  });

  protected readonly canUpload = computed(
    () => this.selectedFile() !== null && this.fileError() === null && !this.uploading()
  );

  /** The API's message for the upload: its file error when it sent one, otherwise the problem's detail or title. */
  protected readonly uploadErrorMessage = computed(() => {
    const error = this.uploadError();

    if (error === null) {
      return null;
    }

    const fileErrors = fieldErrorsFor(error, 'file');
    return fileErrors.length > 0 ? fileErrors.join(' ') : (error.detail ?? error.title);
  });

  protected onFileSelected(event: Event): void {
    const files = (event.target as HTMLInputElement).files;
    this.selectedFile.set(files !== null && files.length > 0 ? files[0] : null);
    this.uploadError.set(null);
    this.notice.set(null);
  }

  protected upload(): void {
    const file = this.selectedFile();

    if (file === null || !this.canUpload()) {
      return;
    }

    this.uploadError.set(null);
    this.notice.set(null);
    this.uploadPercent.set(0);

    this.documentService
      .uploadDocument(this.claimId(), file)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event) => {
          if (event.kind === 'progress') {
            this.uploadPercent.set(event.percent);
            return;
          }

          this.uploadPercent.set(null);
          this.clearSelection();
          this.notice.set({ tone: 'success', text: `${event.document.fileName} was uploaded.` });
          this.reload$.next(false);
        },
        error: (error: unknown) => {
          this.uploadPercent.set(null);
          this.uploadError.set(toApiError(error));
        }
      });
  }

  protected download(document: DocumentView): void {
    this.notice.set(null);
    this.downloadingId.set(document.documentId);

    this.documentService
      .downloadDocument(this.claimId(), document.documentId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => {
          this.downloadingId.set(null);
          saveFile(blob, document.fileName);
        },
        error: (error: unknown) => {
          this.downloadingId.set(null);
          const apiError = toApiError(error);
          const reason =
            apiError.code === ApiErrorCode.DocumentFileMissing
              ? 'Its file is not in document storage.'
              : (apiError.detail ?? apiError.title);
          this.notice.set({ tone: 'warning', text: `${document.fileName} could not be downloaded. ${reason}` });
        }
      });
  }

  protected retry(): void {
    this.reload$.next(true);
  }

  protected dismissNotice(): void {
    this.notice.set(null);
  }

  private clearSelection(): void {
    this.selectedFile.set(null);
    this.fileInput().nativeElement.value = '';
  }
}

/** Hands a downloaded file to the browser under its original name. */
function saveFile(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
