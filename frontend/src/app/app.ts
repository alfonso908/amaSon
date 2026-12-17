import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AvisoActividad } from './ui/actividad';
import { VentanaConfirmacion } from './ui/confirmacion';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, VentanaConfirmacion, AvisoActividad],
  template: `<router-outlet /><app-ventana-confirmacion /><app-actividad />`,
})
export class App {}
