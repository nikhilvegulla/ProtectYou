import { TestBed } from '@angular/core/testing';

import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ClaimStatusBadgeComponent } from './claim-status-badge.component';

describe('ClaimStatusBadgeComponent', () => {
  function render(status: ClaimStatus): HTMLElement {
    const fixture = TestBed.createComponent(ClaimStatusBadgeComponent);
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();
    const badge = fixture.nativeElement.querySelector('.badge');
    if (!(badge instanceof HTMLElement)) {
      throw new Error('Badge not rendered.');
    }
    return badge;
  }

  it('names the status in text, with a tone for its stage', () => {
    const badge = render(ClaimStatus.PendingInformation);

    expect(badge.textContent?.trim()).toBe('Pending information');
    expect(badge.getAttribute('data-tone')).toBe('waiting');
  });

  it('shows settled claims in their own dark green tone', () => {
    expect(render(ClaimStatus.Settled).getAttribute('data-tone')).toBe('settled');
  });

  it('gives rejected claims their own tone', () => {
    expect(render(ClaimStatus.Rejected).getAttribute('data-tone')).toBe('rejected');
  });
});
