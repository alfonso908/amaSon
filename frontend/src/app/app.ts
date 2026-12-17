import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { VentanaConfirmacion } from './ui/confirmacion';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, VentanaConfirmacion],
  template: `<router-outlet /><app-ventana-confirmacion />`,
})
export class App {}
