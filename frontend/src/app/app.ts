import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ThemeService } from './core/theme.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: '<router-outlet />'
})
export class App {
  // Instantiating the theme service applies the saved theme before the first route renders.
  protected readonly theme = inject(ThemeService);
}
