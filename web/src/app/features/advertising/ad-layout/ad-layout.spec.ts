import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { AdPlacement, PublicAdvertisement } from '../advertisement.models';
import { AdLayout } from './ad-layout';

const ADS = `${environment.apiUrl}/public/ads`;

const ad = (id: string, overrides: Partial<PublicAdvertisement> = {}): PublicAdvertisement => ({
  id,
  title: `Anuncio ${id}`,
  text: 'Texto corto',
  buttonLabel: 'Conocer más',
  targetUrl: `https://${id}.test/oferta`,
  hasImage: true,
  ...overrides,
});

@Component({
  imports: [AdLayout],
  template: `<app-ad-layout [placement]="placement()" [minWidth]="minWidth()"><p data-testid="content">Contenido</p></app-ad-layout>`,
})
class Host {
  readonly placement = signal<AdPlacement>('Landing');
  readonly minWidth = signal(1024);
}

/** Simula `matchMedia`: responde según el ancho de la ventana y permite cambiarlo en vivo. */
class FakeMedia {
  private listeners = new Map<string, Set<() => void>>();

  constructor(public width: number) {}

  install(): void {
    const widthNow = (): number => this.width;
    vi.stubGlobal('matchMedia', (query: string) => {
      const min = Number(/min-width:\s*(\d+)px/.exec(query)?.[1] ?? 0);
      const listeners = this.listeners.get(query) ?? new Set<() => void>();
      this.listeners.set(query, listeners);
      return {
        get matches() {
          return widthNow() >= min;
        },
        addEventListener: (_: string, fn: () => void) => listeners.add(fn),
        removeEventListener: (_: string, fn: () => void) => listeners.delete(fn),
      };
    });
  }

  resize(width: number): void {
    this.width = width;
    this.listeners.forEach((set) => set.forEach((fn) => fn()));
  }
}

describe('AdLayout', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<Host>;
  let media: FakeMedia;

  const open = (width = 1280, minWidth = 1024): void => {
    media = new FakeMedia(width);
    media.install();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Host);
    fixture.componentInstance.minWidth.set(minWidth);
    fixture.detectChanges();
  };

  const list = (placement: AdPlacement) =>
    http.expectOne((r) => r.method === 'GET' && r.url === ADS && r.params.get('placement') === placement);
  const cards = () => fixture.nativeElement.querySelectorAll('[data-testid="ad-card"]') as NodeListOf<HTMLElement>;
  const sidebar = () => fixture.nativeElement.querySelector('[data-testid="ad-sidebar"]') as HTMLElement | null;

  afterEach(() => {
    http.verify();
    vi.unstubAllGlobals();
  });

  it('always shows the page content', () => {
    open();
    list('Landing').flush([]);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="content"]')?.textContent).toBe('Contenido');
  });

  it('asks for the ads of its page and shows a card per ad, in the order received', () => {
    open();
    list('Landing').flush([ad('a'), ad('b', { text: null, hasImage: false })]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    const found = cards();
    expect(found).toHaveLength(2);
    expect(found[0].textContent).toContain('Anuncio a');
    expect(found[0].textContent).toContain('Publicidad');
    expect(found[1].textContent).toContain('Anuncio b');
    expect(found[0].querySelector('img')?.getAttribute('src')).toBe(`${environment.apiUrl}/public/ads/a/image`);
    expect(found[1].querySelector('img')).toBeNull();
  });

  it('links the button to the target in a new tab, without leaking the opener', () => {
    open();
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    const link = cards()[0].querySelector('a') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('https://a.test/oferta');
    expect(link.target).toBe('_blank');
    expect(link.rel).toBe('noopener noreferrer sponsored');
    expect(link.textContent).toContain('Conocer más');
  });

  it('counts one view per ad when they are shown, and nothing else', () => {
    open();
    list('Landing').flush([ad('a'), ad('b')]);

    const views = http.expectOne(`${ADS}/views`);
    expect(views.request.method).toBe('POST');
    expect(views.request.body).toEqual({ ids: ['a', 'b'] });
    views.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    http.expectNone(`${ADS}/views`);
  });

  it('counts a click each time the button is pressed', () => {
    open();
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    const link = cards()[0].querySelector('a') as HTMLAnchorElement;
    link.addEventListener('click', (e) => e.preventDefault()); // jsdom no navega

    link.click();
    http.expectOne(`${ADS}/a/click`).flush(null, { status: 204, statusText: 'No Content' });
    link.click();
    http.expectOne(`${ADS}/a/click`).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('counts a click on the middle button but not on the right one', () => {
    open();
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    const link = cards()[0].querySelector('a') as HTMLAnchorElement;

    link.dispatchEvent(new MouseEvent('auxclick', { button: 2, bubbles: true }));
    http.expectNone(`${ADS}/a/click`);

    link.dispatchEvent(new MouseEvent('auxclick', { button: 1, bubbles: true }));
    http.expectOne(`${ADS}/a/click`).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('keeps working when counting a click fails', () => {
    open();
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    const link = cards()[0].querySelector('a') as HTMLAnchorElement;
    link.addEventListener('click', (e) => e.preventDefault());

    link.click();
    http.expectOne(`${ADS}/a/click`).flush('error', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(cards()).toHaveLength(1);
  });

  it('reserves no space when the page has no ads', () => {
    open();
    list('Landing').flush([]);
    fixture.detectChanges();

    expect(sidebar()).toBeNull();
    http.expectNone(`${ADS}/views`);
  });

  it('shows the page without ads when the request fails', () => {
    open();
    list('Landing').flush('error', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(sidebar()).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="content"]')).not.toBeNull();
  });

  it('does not ask for ads on a narrow screen, so no view is counted that nobody saw', () => {
    open(800);

    http.expectNone((r) => r.url.startsWith(ADS));
    expect(sidebar()).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="content"]')).not.toBeNull();
  });

  it('asks for the ads once the window becomes wide, and hides them when it narrows again', () => {
    open(800);
    http.expectNone((r) => r.url.startsWith(ADS));

    media.resize(1280);
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(cards()).toHaveLength(1);

    media.resize(800);
    fixture.detectChanges();
    expect(sidebar()).toBeNull();

    // Al volver a ensancharse no se vuelve a pedir ni a contar: las vistas son una por página abierta.
    media.resize(1280);
    fixture.detectChanges();
    expect(cards()).toHaveLength(1);
    http.expectNone((r) => r.url.startsWith(ADS));
  });

  it('asks for more width when the page says so (the workspace has a side menu)', () => {
    open(1100, 1280);
    http.expectNone((r) => r.url.startsWith(ADS));

    media.resize(1400);
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('asks again when the same layout moves to another page', () => {
    open();
    list('Landing').flush([ad('a')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    fixture.componentInstance.placement.set('Zones');
    fixture.detectChanges();

    list('Zones').flush([ad('z')]);
    http.expectOne(`${ADS}/views`).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(cards()).toHaveLength(1);
    expect(cards()[0].textContent).toContain('Anuncio z');
  });
});
