import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { CASELOAD_PAGE_SIZES } from '../../../models/claim/claim-caseload-query.model';

/** Server-side pagination controls: range summary, rows per page and page navigation. */
@Component({
  selector: 'app-claim-caseload-pagination',
  templateUrl: './claim-caseload-pagination.component.html',
  styleUrl: './claim-caseload-pagination.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadPaginationComponent {
  readonly pageNumber = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly totalPages = input.required<number>();

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pageSizes = CASELOAD_PAGE_SIZES;

  protected readonly firstItem = computed(() =>
    this.totalCount() === 0 ? 0 : Math.min((this.pageNumber() - 1) * this.pageSize() + 1, this.totalCount())
  );
  protected readonly lastItem = computed(() => Math.min(this.pageNumber() * this.pageSize(), this.totalCount()));
  protected readonly isFirstPage = computed(() => this.pageNumber() <= 1);
  protected readonly isLastPage = computed(() => this.pageNumber() >= this.totalPages());

  protected goTo(pageNumber: number): void {
    if (pageNumber >= 1 && pageNumber !== this.pageNumber()) {
      this.pageChange.emit(pageNumber);
    }
  }

  protected onPageSizeSelected(event: Event): void {
    if (event.target instanceof HTMLSelectElement) {
      const pageSize = Number(event.target.value);

      if (this.pageSizes.includes(pageSize)) {
        this.pageSizeChange.emit(pageSize);
      }
    }
  }
}
