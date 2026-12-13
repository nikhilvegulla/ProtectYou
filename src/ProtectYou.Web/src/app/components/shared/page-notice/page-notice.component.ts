import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Tone of a page notice: confirmation of a completed action, or a warning that needs attention. */
export type PageNoticeTone = 'success' | 'warning';

/** A dismissible message at the top of a page, announced politely to screen readers. */
@Component({
  selector: 'app-page-notice',
  template: `
    <div class="notice" [attr.data-tone]="tone()" role="status">
      <p>{{ text() }}</p>
      <button type="button" class="button button--secondary button--small" (click)="dismissed.emit()">
        Dismiss<span class="visually-hidden"> message</span>
      </button>
    </div>
  `,
  styleUrl: './page-notice.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class PageNoticeComponent {
  readonly tone = input.required<PageNoticeTone>();
  readonly text = input.required<string>();
  readonly dismissed = output<void>();
}
