/** Largest file the API accepts (10 MB), matching the backend's `DocumentFileRules.MaxFileSizeBytes`. */
export const MAX_DOCUMENT_SIZE_BYTES = 10 * 1024 * 1024;

/** File extensions the API accepts. The API also checks the file's content, which the browser cannot. */
export const ALLOWED_DOCUMENT_EXTENSIONS: readonly string[] = ['.pdf', '.jpg', '.jpeg', '.png'];

/** For the file input's `accept` attribute. */
export const DOCUMENT_ACCEPT = [...ALLOWED_DOCUMENT_EXTENSIONS, 'application/pdf', 'image/jpeg', 'image/png'].join(',');

/** Shown next to the file picker. */
export const DOCUMENT_LIMITS_LABEL = 'PDF, JPG or PNG, up to 10 MB.';

const CONTENT_TYPE_LABELS: Readonly<Record<string, string>> = {
  'application/pdf': 'PDF',
  'image/jpeg': 'JPEG image',
  'image/png': 'PNG image'
};

/** The parts of a `File` the checks need. */
export interface DocumentFileInfo {
  readonly name: string;
  readonly size: number;
}

/**
 * Checks what the browser can know before uploading: an allowed extension and a size between 1 byte and 10 MB.
 * Returns the message to show, or `null` when the file can be uploaded. The API repeats these checks.
 */
export function documentFileError(file: DocumentFileInfo): string | null {
  const dot = file.name.lastIndexOf('.');
  const extension = dot < 0 ? '' : file.name.slice(dot).toLowerCase();

  if (!ALLOWED_DOCUMENT_EXTENSIONS.includes(extension)) {
    return 'Only PDF, JPG and PNG files can be uploaded.';
  }

  if (file.size === 0) {
    return 'The file is empty.';
  }

  if (file.size > MAX_DOCUMENT_SIZE_BYTES) {
    return `The file is ${formatFileSize(file.size)}; the limit is 10 MB.`;
  }

  return null;
}

/** `1536` → `1.5 KB`. */
export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }

  const kilobytes = bytes / 1024;
  return kilobytes < 1024 ? `${kilobytes.toFixed(1)} KB` : `${(kilobytes / 1024).toFixed(1)} MB`;
}

/** `application/pdf` → `PDF`; an unknown type is shown as sent. */
export function documentTypeLabel(contentType: string): string {
  return CONTENT_TYPE_LABELS[contentType] ?? contentType;
}
