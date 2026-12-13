import { documentFileError, documentTypeLabel, formatFileSize, MAX_DOCUMENT_SIZE_BYTES } from './document-file.model';

describe('document file checks', () => {
  it('accepts PDF, JPG, JPEG and PNG files of 1 byte to 10 MB, in any letter case', () => {
    expect(documentFileError({ name: 'estimate.pdf', size: 1 })).toBeNull();
    expect(documentFileError({ name: 'photo.JPG', size: 2048 })).toBeNull();
    expect(documentFileError({ name: 'photo.jpeg', size: 2048 })).toBeNull();
    expect(documentFileError({ name: 'scan.png', size: MAX_DOCUMENT_SIZE_BYTES })).toBeNull();
  });

  it('rejects other extensions', () => {
    for (const name of ['invoice.docx', 'photo.gif', 'archive.pdf.zip', 'no-extension']) {
      expect(documentFileError({ name, size: 10 })).toBe('Only PDF, JPG and PNG files can be uploaded.');
    }
  });

  it('rejects empty files and files above 10 MB', () => {
    expect(documentFileError({ name: 'empty.pdf', size: 0 })).toBe('The file is empty.');
    expect(documentFileError({ name: 'large.png', size: MAX_DOCUMENT_SIZE_BYTES + 1 })).toBe(
      'The file is 10.0 MB; the limit is 10 MB.'
    );
    expect(documentFileError({ name: 'large.png', size: 12 * 1024 * 1024 })).toBe('The file is 12.0 MB; the limit is 10 MB.');
  });

  it('formats sizes in bytes, kilobytes or megabytes', () => {
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(1536)).toBe('1.5 KB');
    expect(formatFileSize(611904)).toBe('597.6 KB');
    expect(formatFileSize(5 * 1024 * 1024)).toBe('5.0 MB');
  });

  it('labels the stored content types', () => {
    expect(documentTypeLabel('application/pdf')).toBe('PDF');
    expect(documentTypeLabel('image/jpeg')).toBe('JPEG image');
    expect(documentTypeLabel('image/png')).toBe('PNG image');
    expect(documentTypeLabel('text/plain')).toBe('text/plain');
  });
});
