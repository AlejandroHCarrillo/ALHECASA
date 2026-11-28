import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { PublicSiteSettings } from '../../../features/site-settings/site-settings.models';
import { ZoneLink } from '../../../features/zones/zone.models';
import { Footer } from './footer';

const SETTINGS_URL = `${environment.apiUrl}/public/settings`;
const ZONES_URL = `${environment.apiUrl}/public/zones`;

const settings = (overrides: Partial<PublicSiteSettings> = {}): PublicSiteSettings => ({
  companyName: 'Mi empresa, S.A. de C.V.',
  contactEmail: 'contacto@empresa.example',
  privacyEmail: 'privacidad@empresa.example',
  whatsAppNumber: '5215512345678',
  supportHours: 'Lunes a sábado de 9:00 a 19:00 h',
  address: 'Av. Ejemplo 123, Guadalajara',
  facebookUrl: 'https://facebook.com/empresa',
  instagramUrl: 'https://instagram.com/empresa',
  xUrl: null,
  youTubeUrl: null,
  ...overrides,
});

const zone = (overrides: Partial<ZoneLink> = {}): ZoneLink => ({
  name: 'Guadalajara',
  cityName: 'Guadalajara',
  citySlug: 'guadalajara',
  neighborhoodSlug: null,
  saleCount: 4,
  rentCount: 1,
  ...overrides,
});

describe('Footer', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<Footer>;

  const root = () => fixture.nativeElement as HTMLElement;
  const q = (testId: string) => root().querySelector(`[data-testid="${testId}"]`) as HTMLElement | null;

  const open = (session = false): void => {
    HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
    localStorage.clear();
    if (session) {
      localStorage.setItem(
        'alhecasa.session',
        JSON.stringify({
          token: 'jwt',
          expiresAt: new Date(Date.now() + 60_000).toISOString(),
          user: { id: 'me', fullName: 'Me', email: 'me@a.com', role: 'Seller', agencyId: 'agency-1', agencyName: null },
        }),
      );
    }

    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Footer);
    fixture.detectChanges();
  };

  const flush = (data: PublicSiteSettings | null, zones: ZoneLink[] = []): void => {
    http.expectOne(SETTINGS_URL).flush(data ?? {}, data ? { status: 200, statusText: 'OK' } : { status: 500, statusText: 'Server Error' });
    http.expectOne((r) => r.url === ZONES_URL && r.params.get('limit') === '6').flush(zones);
    fixture.detectChanges();
  };

  afterEach(() => localStorage.clear());

  it('shows the contact data the platform administrator configured', () => {
    open();
    flush(settings());

    expect(q('footer-email')?.getAttribute('href')).toBe('mailto:contacto@empresa.example');
    expect(q('footer-whatsapp')?.getAttribute('href')).toBe('https://wa.me/5215512345678');
    expect(q('footer-whatsapp')?.textContent).toContain('+52 55 1234 5678');
    expect(q('footer-hours')?.textContent).toContain('Lunes a sábado de 9:00 a 19:00 h');
    expect(q('footer-address')?.textContent).toContain('Av. Ejemplo 123, Guadalajara');
    expect(q('footer-arco')?.getAttribute('href')).toContain('mailto:privacidad@empresa.example');
  });

  it('shows the company name and the current year in the copyright line', () => {
    open();
    flush(settings());

    expect(q('footer-copyright')?.textContent).toContain(`© ${new Date().getFullYear()} Mi empresa, S.A. de C.V.`);
  });

  it('shows only the social networks that are configured, opening in a new tab', () => {
    open();
    flush(settings());

    const links = Array.from(q('footer-socials')?.querySelectorAll('a') ?? []);
    expect(links.map((a) => a.getAttribute('aria-label'))).toEqual(['Facebook', 'Instagram']);
    expect(links.every((a) => a.getAttribute('target') === '_blank' && a.getAttribute('rel')?.includes('noopener'))).toBe(true);
  });

  it('hides what is not configured', () => {
    open();
    flush(
      settings({
        contactEmail: null,
        privacyEmail: null,
        whatsAppNumber: null,
        supportHours: null,
        address: null,
        facebookUrl: null,
        instagramUrl: null,
      }),
    );

    expect(q('footer-contact')).toBeNull();
    expect(q('footer-socials')).toBeNull();
    expect(q('footer-arco')).toBeNull();
    expect(q('footer-copyright')?.textContent).toContain('Mi empresa, S.A. de C.V.');
  });

  it('keeps showing the platform name when the settings fail to load', () => {
    open();
    flush(null);

    expect(q('footer-copyright')?.textContent).toContain('© ' + new Date().getFullYear() + ' ALHECASA');
    expect(q('footer-contact')).toBeNull();
  });

  it('links the zones with properties, in the operation with more properties', () => {
    open();
    flush(settings(), [zone(), zone({ name: 'Americana', neighborhoodSlug: 'americana', saleCount: 0, rentCount: 5 })]);

    const links = Array.from(q('footer-zones')?.querySelectorAll('a') ?? []);
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/venta/guadalajara', '/renta/guadalajara/americana']);
    expect(links[1].textContent?.trim()).toBe('Americana, Guadalajara');
  });

  it('has no zones column when there are no zones', () => {
    open();
    flush(settings(), []);

    expect(q('footer-zones')).toBeNull();
  });

  it('invites visitors to publish and to sign in', () => {
    open();
    flush(settings());

    expect(q('footer-cta')).not.toBeNull();
    expect(q('footer-register')?.getAttribute('href')).toBe('/registro');
    expect(root().querySelector('a[href="/login"]')).not.toBeNull();
  });

  it('sends a signed-in user to their panel instead of the sign-up', () => {
    open(true);
    flush(settings());

    expect(q('footer-cta')).toBeNull();
    expect(root().querySelector('a[href="/registro"]')).toBeNull();
    expect(root().querySelector('a[href="/login"]')).toBeNull();
    expect(q('footer-panel')?.getAttribute('href')).toBe('/inicio');
  });

  it('opens the privacy notice with the privacy email, and closes it', () => {
    open();
    flush(settings());

    q('footer-privacy')?.click();
    fixture.detectChanges();

    expect(root().querySelector('[data-testid="privacy-notice"]')).not.toBeNull();
    expect(q('privacy-contact')?.textContent).toContain('privacidad@empresa.example');

    q('privacy-close')?.click();
    fixture.detectChanges();
    expect(root().querySelector('app-privacy-notice-modal')).toBeNull();
  });

  it('opens the terms with the company name, and closes them', () => {
    open();
    flush(settings());

    q('footer-terms')?.click();
    fixture.detectChanges();

    expect(root().querySelector('[data-testid="terms-notice"]')).not.toBeNull();
    expect(q('terms-company')?.textContent).toBe('Mi empresa, S.A. de C.V.');

    q('terms-close')?.click();
    fixture.detectChanges();
    expect(root().querySelector('app-terms-notice-modal')).toBeNull();
  });
});
