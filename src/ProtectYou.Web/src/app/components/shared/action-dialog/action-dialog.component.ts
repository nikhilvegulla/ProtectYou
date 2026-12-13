import { ChangeDetectionStrategy, Component, ElementRef, input, output, viewChild } from '@angular/core';

let nextDialogId = 0;

/**
 * A modal dialog for one workflow action, built on the native `<dialog>` element: the browser traps focus, closes
 * it with Escape and returns focus to the button that opened it. While `busy`, it cannot be closed.
 */
@Component({
  selector: 'app-action-dialog',
  templateUrl: './action-dialog.component.html',
  styleUrl: './action-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ActionDialogComponent {
  readonly heading = input.required<string>();
  readonly busy = input(false);
  /** Emitted whenever the dialog closes, however it was closed. */
  readonly closed = output<void>();

  protected readonly headingId = `action-dialog-heading-${nextDialogId++}`;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  open(): void {
    const dialog = this.dialog().nativeElement;

    if (!dialog.open) {
      dialog.showModal();
    }
  }

  close(): void {
    const dialog = this.dialog().nativeElement;

    if (dialog.open) {
      dialog.close();
    }
  }

  protected onCancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
