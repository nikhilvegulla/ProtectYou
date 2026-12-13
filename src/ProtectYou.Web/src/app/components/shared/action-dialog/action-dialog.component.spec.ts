import { Component, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { ActionDialogComponent } from './action-dialog.component';

@Component({
  imports: [ActionDialogComponent],
  template: `<app-action-dialog heading="Edit" [busy]="busy" (closed)="closedCount = closedCount + 1">
    <p>Body</p>
  </app-action-dialog>`
})
class HostComponent {
  busy = false;
  closedCount = 0;
  readonly dialog = viewChild.required(ActionDialogComponent);
}

describe('ActionDialogComponent', () => {
  it('opens as a labelled modal and reports when it closes', async () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const dialog = element.querySelector('dialog') as HTMLDialogElement;

    fixture.componentInstance.dialog().open();
    expect(dialog.open).toBeTrue();
    expect(document.getElementById(dialog.getAttribute('aria-labelledby') ?? '')?.textContent).toBe('Edit');
    expect(dialog.textContent).toContain('Body');

    // The browser fires a dialog's close event asynchronously; wait for that event itself.
    const closeEvent = new Promise((resolve) => dialog.addEventListener('close', resolve, { once: true }));
    (element.querySelector('.dialog-close') as HTMLButtonElement).click();
    expect(dialog.open).toBeFalse();
    await closeEvent;
    expect(fixture.componentInstance.closedCount).toBe(1);
  });

  it('cannot be cancelled with Escape while busy', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.busy = true;
    fixture.detectChanges();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector('dialog') as HTMLDialogElement;
    fixture.componentInstance.dialog().open();

    const cancel = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(cancel);

    expect(cancel.defaultPrevented).toBeTrue();
    fixture.componentInstance.dialog().close();
  });
});
