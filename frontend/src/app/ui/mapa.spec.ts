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

describe('Mapa: tocar una furgoneta', () => {
  it('elige su ruta y deja abierto el globo con el teléfono', () => {
    const f = TestBed.createComponent(Mapa);
    document.body.append(f.nativeElement);
    f.componentRef.setInput('marcadores', [{
      id: 'r1', lat: 40.4, lng: -3.7, titulo: 'Pedro', tipo: 'furgoneta', grupo: 1,
      ficha: { titulo: 'Pedro', lineas: ['Ruta 1'], enlace: { texto: 'Llamar al 600', url: 'tel:600' } },
    }]);
    f.componentRef.setInput('foco', null);
    const elegidas: (string | number)[] = [];
    f.componentInstance.elegir.subscribe((id) => {
      elegidas.push(id);
      f.componentRef.setInput('foco', 1);
    });
    f.detectChanges();
    TestBed.tick();
    const nodo: HTMLElement = f.nativeElement;
    nodo.querySelector<HTMLElement>('.leaflet-marker-icon')!.click();
    f.detectChanges();
    TestBed.tick();
    expect(elegidas).toEqual(['r1']);
    const enlace = nodo.querySelector<HTMLAnchorElement>('.ficha a')!;
    expect(enlace.getAttribute('href')).toBe('tel:600');
    expect(enlace.target).toBe('');
    f.destroy();
  });
});
