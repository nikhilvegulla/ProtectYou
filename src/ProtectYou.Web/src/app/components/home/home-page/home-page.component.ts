import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Landing page of the workbench. Replaced by the claims list when that feature is built. */
@Component({
  selector: 'app-home-page',
  templateUrl: './home-page.component.html',
  styleUrl: './home-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class HomePageComponent {}
