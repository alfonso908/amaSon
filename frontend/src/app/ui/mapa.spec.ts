import { TestBed } from '@angular/core/testing';
import { Mapa } from './mapa';

describe('Mapa', () => {
  it('el nombre de una marca se lee como texto, nunca como HTML', () => {
    const f = TestBed.createComponent(Mapa);
    document.body.append(f.nativeElement);
    const nombre = 'Kiosco <img src=x data-ataque>';
    f.componentRef.setInput('marcadores', [{ id: 1, lat: 40.4, lng: -3.7, titulo: nombre }]);
    f.detectChanges();
    TestBed.tick();
    const nodo: HTMLElement = f.nativeElement;
    nodo.querySelector('.mapa-marcador')!.dispatchEvent(new MouseEvent('mouseover', { bubbles: true }));
    expect(nodo.querySelector('.leaflet-tooltip')?.textContent).toBe(nombre);
    expect(nodo.querySelector('[data-ataque]')).toBeNull();
    f.destroy();
  });
});
