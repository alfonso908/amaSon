import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MapaLogistica } from './mapa-logistica';

describe('Seguimiento de furgonetas', () => {
  it('conserva la huella seleccionada si el itinerario por calles no está disponible', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const mapa = TestBed.runInInjectionContext(() => new MapaLogistica());
    const fecha = new Date().toLocaleDateString('sv-SE');
    const ruta = {
      id: 1, fecha, estado: 'en_curso', paradas: [], recorridoPrevisto: [],
      recorrido: [{ latitud: 40, longitud: -3 }, { latitud: 40.1, longitud: -3.1 }],
    };
    http.expectOne(r => r.url === '/api/logistica/mapa').flush({ fecha, rutas: [ruta] });
    http.expectOne('/api/logistica/simulador').flush({ activo: false });

    expect(mapa['lineas']()).toEqual([]);
    mapa['elegida'].set(ruta.id);
    expect(mapa['rutasSinTrazado']()).toBeTrue();
    expect(mapa['lineas']()).toEqual([
      { puntos: [[40, -3], [40.1, -3.1]], color: '#16241d', huella: true, grupo: ruta.id },
    ]);
    http.verify();
  });

  for (const simulada of [true, false]) {
    it(`consulta cada 500 ms sin solapar peticiones ni actualizar otro día (simulada=${simulada})`, () => {
      jasmine.clock().install();
      jasmine.clock().mockDate(new Date());
      spyOnProperty(document, 'hidden').and.returnValue(false);
      try {
        TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
        const http = TestBed.inject(HttpTestingController);
        const mapa = TestBed.runInInjectionContext(() => new MapaLogistica());
        const fecha = new Date().toLocaleDateString('sv-SE');
        const ruta = { id: 1, estado: 'en_curso', fecha, paradas: [], recorrido: [], recorridoPrevisto: [] };
        http.expectOne(r => r.url === '/api/logistica/mapa').flush({ fecha, rutas: [ruta] });
        http.expectOne('/api/logistica/simulador').flush({ activo: simulada });
        const url = '/api/logistica/mapa/posiciones';
        jasmine.clock().tick(500);
        const pendiente = http.expectOne(url);
        jasmine.clock().tick(2000);
        http.expectNone(url);
        const ultima = { fechaHora: fecha + 'T09:00:00', latitud: 40, longitud: -3, simulada };
        pendiente.flush([{ id: 1, ultima, desviada: true, desvioKm: 2.5 }]);
        expect(mapa['desviadas']()[0].ultima).toEqual(ultima);
        jasmine.clock().tick(500);
        const tardia = http.expectOne(url);
        mapa['cambiarFecha']('2020-01-01');
        expect(tardia.cancelled).toBe(true);
        http.expectOne(r => r.url === '/api/logistica/mapa').flush({ fecha: '2020-01-01', rutas: [] });
        jasmine.clock().tick(20000);
        http.verify();
      } finally {
        TestBed.resetTestingModule();
        jasmine.clock().uninstall();
      }
    });
  }
});
