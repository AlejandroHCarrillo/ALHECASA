import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../environments/environment';
import { UserRole } from '../core/models/user-role';
import { Shell } from './shell';

describe('Shell menu', () => {
  const open = (role: UserRole): string[] => {
    localStorage.setItem(
      'alhecasa.session',
      JSON.stringify({
        token: 'jwt',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        user: { id: 'me', fullName: 'Me', email: 'me@a.com', role, agencyId: role === UserRole.PlatformAdmin ? null : 'a', agencyName: null },
      }),
    );
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    return Array.from(fixture.nativeElement.querySelectorAll('nav a') as NodeListOf<HTMLAnchorElement>).map((a) => a.getAttribute('aria-label') ?? '');
  };

  const openIndividual = (): string[] => {
    localStorage.setItem(
      'alhecasa.session',
      JSON.stringify({
        token: 'jwt',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        user: { id: 'me', fullName: 'Ana', email: 'a@a.com', role: UserRole.AgencyAdmin, agencyId: 'a', agencyName: 'Ana', isIndividual: true },
      }),
    );
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    return Array.from(fixture.nativeElement.querySelectorAll('nav a') as NodeListOf<HTMLAnchorElement>).map((a) => a.getAttribute('aria-label') ?? '');
  };

  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  it.each([UserRole.AgencyAdmin, UserRole.Supervisor, UserRole.Seller])('%s sees the gallery, next to Propiedades', (role) => {
    const items = open(role);

    expect(items).toContain('Galería');
    expect(items.indexOf('Galería')).toBe(items.indexOf('Propiedades') + 1);
  });

  it('the platform administrator has no gallery (it belongs to an agency)', () => {
    expect(open(UserRole.PlatformAdmin)).not.toContain('Galería');
  });

  it('a client sees neither the gallery nor the inventory', () => {
    const items = open(UserRole.Client);

    expect(items).not.toContain('Galería');
    expect(items).not.toContain('Propiedades');
  });
  it.each([UserRole.AgencyAdmin, UserRole.Supervisor, UserRole.Seller])('%s sees the inquiries inbox', (role) => {
    expect(open(role)).toContain('Solicitudes de informes');
  });

  it.each([UserRole.PlatformAdmin, UserRole.Client])('%s does not see the inquiries inbox', (role) => {
    expect(open(role)).not.toContain('Solicitudes de informes');
  });
  it('hides the users option from a free individual account, which has a single user', () => {
    const items = openIndividual();

    expect(items).not.toContain('Usuarios');
    expect(items).toContain('Propiedades');
    expect(items).toContain('Solicitudes de informes');
  });

  it('only the platform administrator manages the plans and the subscriptions', () => {
    expect(open(UserRole.PlatformAdmin)).toEqual(expect.arrayContaining(['Planes', 'Suscripciones']));

    for (const role of [UserRole.AgencyAdmin, UserRole.Supervisor, UserRole.Seller, UserRole.Client]) {
      TestBed.resetTestingModule();
      const items = open(role);
      expect(items).not.toContain('Planes');
      expect(items).not.toContain('Suscripciones');
    }
  });

  it('puts the advertising sidebar of the work area next to the page, only on wide screens (the side menu takes room)', () => {
    const query = (width: number) => {
      vi.stubGlobal('matchMedia', (q: string) => ({
        matches: width >= Number(/min-width:\s*(\d+)px/.exec(q)?.[1]),
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
      }));
    };
    const requests = (): HttpTestingController => TestBed.inject(HttpTestingController);
    const ads = (r: { url: string }) => r.url === `${environment.apiUrl}/public/ads`;

    try {
      query(1279);
      open(UserRole.Seller);
      requests().expectNone(ads);

      TestBed.resetTestingModule();
      query(1280);
      open(UserRole.Seller);
      const request = requests().expectOne((r) => ads(r) && r.params.get('placement') === 'Workspace');
      expect(request.request.method).toBe('GET');
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it('only the platform administrator manages the settings', () => {
    expect(open(UserRole.PlatformAdmin)).toContain('Configuración');

    for (const role of [UserRole.AgencyAdmin, UserRole.Supervisor, UserRole.Seller, UserRole.Client]) {
      TestBed.resetTestingModule();
      expect(open(role)).not.toContain('Configuración');
    }
  });

  it('only the platform administrator manages the advertising', () => {
    expect(open(UserRole.PlatformAdmin)).toContain('Publicidad');

    for (const role of [UserRole.AgencyAdmin, UserRole.Supervisor, UserRole.Seller, UserRole.Client]) {
      TestBed.resetTestingModule();
      expect(open(role)).not.toContain('Publicidad');
    }
  });

  it('only the account administrator sees «Mi plan», where plans are bought', () => {
    expect(open(UserRole.AgencyAdmin)).toContain('Mi plan');
    TestBed.resetTestingModule();
    expect(openIndividual()).toContain('Mi plan');

    for (const role of [UserRole.PlatformAdmin, UserRole.Supervisor, UserRole.Seller, UserRole.Client]) {
      TestBed.resetTestingModule();
      expect(open(role)).not.toContain('Mi plan');
    }
  });
});
