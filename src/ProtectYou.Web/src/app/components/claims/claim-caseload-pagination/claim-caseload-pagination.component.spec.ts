import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ClaimCaseloadPaginationComponent } from './claim-caseload-pagination.component';

describe('ClaimCaseloadPaginationComponent', () => {
  let fixture: ComponentFixture<ClaimCaseloadPaginationComponent>;
  let element: HTMLElement;

  function render(pageNumber: number, totalCount: number, pageSize = 25): void {
    fixture = TestBed.createComponent(ClaimCaseloadPaginationComponent);
    fixture.componentRef.setInput('pageNumber', pageNumber);
    fixture.componentRef.setInput('pageSize', pageSize);
    fixture.componentRef.setInput('totalCount', totalCount);
    fixture.componentRef.setInput('totalPages', Math.ceil(totalCount / pageSize));
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  function button(name: string): HTMLButtonElement {
    const found = Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim().startsWith(name));
    if (!found) {
      throw new Error(`No ${name} button.`);
    }
    return found;
  }

  it('describes the visible range', () => {
    render(2, 60);

    expect(element.querySelector('.range')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('Showing 26–50 of 60 claims');
    expect(element.querySelector('.page-indicator')?.textContent).toBe('Page 2 of 3');
  });

  it('disables First and Previous on the first page, and Next and Last on the last page', () => {
    render(1, 60);
    expect(button('First').disabled).toBeTrue();
    expect(button('Previous').disabled).toBeTrue();
    expect(button('Next').disabled).toBeFalse();

    render(3, 60);
    expect(button('Next').disabled).toBeTrue();
    expect(button('Last').disabled).toBeTrue();
  });

  it('emits the requested page and page size', () => {
    render(2, 60);
    const pages: number[] = [];
    const sizes: number[] = [];
    fixture.componentInstance.pageChange.subscribe((page) => pages.push(page));
    fixture.componentInstance.pageSizeChange.subscribe((size) => sizes.push(size));

    button('Next').click();
    button('Previous').click();
    button('Last').click();
    const select = element.querySelector('select');
    if (select === null) {
      throw new Error('No page size select.');
    }
    select.value = '50';
    select.dispatchEvent(new Event('change'));

    expect(pages).toEqual([3, 1, 3]);
    expect(sizes).toEqual([50]);
  });
});
