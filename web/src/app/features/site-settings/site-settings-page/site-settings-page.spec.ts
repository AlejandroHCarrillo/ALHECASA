import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';
import { environment } from '../../../../environments/environment';
import { ToastService } from '../../../shared/services/toast.service';
import { PublicSiteSettingsService } from '../public-site-settings.service';
import { SiteSettings } from '../site-settings.models';
import { SiteSettingsPage, whatsAppValidator } from './site-settings-page';

const URL = `${environment.apiUrl}/settings`;

const settings = (overrides: Partial<SiteSettings> = {}): SiteSettings => ({
  companyName: 'Mi empresa, S.A. de C.V.',
  contactEmail: 'contacto@empresa.example',
  privacyEmail: null,
  whatsAppNumber: '5215512345678',
  supportHours: 'Lunes a viernes',
  address: null,
  facebookUrl: 'https://facebook.com/empresa',
  instagramUrl: null,
  xUrl: null,
  youTubeUrl: null,
  updatedAt: '2026-11-28T10:00:00Z',
  ...overrides,
});

describe('whatsAppValidator', () => {
  const check = (value: string) => whatsAppValidator(new FormControl(value, { nonNullable: true }));

  it.each(['', '  ', '5215512345678', '+52 1 55 1234 5678', '(55) 1234-5678'])('accepts "%s"', (value) => {
    expect(check(value)).toBeNull();
  });

  it.each(['12345', 'abcdefghijk', '1234567890123456', '55 1234 5678 ext 3'])('rejects "%s"', (value) => {
    expect(check(value)).toEqual({ whatsApp: true });
  });
});

describe('SiteSettingsPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<SiteSettingsPage>;

  const root = () => fixture.nativeElement as HTMLElement;
  const input = (id: string) => root().querySelector(`#${id}`) as HTMLInputElement;
  const type = (id: string, value: string): void => {
    const el = input(id);
    el.value = value;
    el.dispatchEvent(new Event('input'));
  };
  const toasts = () => TestBed.inject(ToastService).toasts().map((t) => t.message);

  const open = (loaded: SiteSettings = settings()): void => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SiteSettingsPage);
    fixture.detectChanges();
    http.expectOne(URL).flush(loaded);
    fixture.detectChanges();
  };

  const submit = (): void => {
    (root().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  it('shows the saved settings in the form', () => {
    open();

    expect(input('cfg-company').value).toBe('Mi empresa, S.A. de C.V.');
    expect(input('cfg-email').value).toBe('contacto@empresa.example');
    expect(input('cfg-whatsapp').value).toBe('5215512345678');
    expect(input('cfg-privacy').value).toBe('');
    expect(input('cfg-facebookUrl').value).toBe('https://facebook.com/empresa');
    expect(root().querySelector('[data-testid="updated-at"]')?.textContent).toContain('Última modificación');
  });

  it('shows an error when the settings fail to load', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SiteSettingsPage);
    fixture.detectChanges();
    http.expectOne(URL).flush({}, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(root().querySelector('[role="alert"]')).not.toBeNull();
    expect(root().querySelector('form')).toBeNull();
  });

  it('saves the changes, sends blank fields as null, and tells the footer right away', () => {
    open();
    const publicSettings = TestBed.inject(PublicSiteSettingsService);

    type('cfg-company', '  Otra empresa  ');
    type('cfg-email', '');
    type('cfg-hours', 'Todos los días');
    submit();

    const request = http.expectOne(URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      companyName: 'Otra empresa',
      address: null,
      contactEmail: null,
      privacyEmail: null,
      whatsAppNumber: '5215512345678',
      supportHours: 'Todos los días',
      facebookUrl: 'https://facebook.com/empresa',
      instagramUrl: null,
      xUrl: null,
      youTubeUrl: null,
    });

    request.flush(settings({ companyName: 'Otra empresa', contactEmail: null, supportHours: 'Todos los días' }));
    fixture.detectChanges();

    expect(toasts()).toContain('Configuración guardada correctamente.');
    expect(publicSettings.settings().companyName).toBe('Otra empresa');
    expect(publicSettings.settings().supportHours).toBe('Todos los días');
  });

  it('gives the footer the contact email for privacy when no other one is set', () => {
    open();
    const publicSettings = TestBed.inject(PublicSiteSettingsService);

    submit();
    http.expectOne(URL).flush(settings({ privacyEmail: null }));

    expect(publicSettings.settings().privacyEmail).toBe('contacto@empresa.example');
  });

  it.each([
    ['cfg-company', '   ', 'La razón social es obligatoria.'],
    ['cfg-email', 'no-es-correo', 'Escribe un correo válido.'],
    ['cfg-whatsapp', '123', 'Escribe un número de 10 a 15 dígitos'],
    ['cfg-facebookUrl', 'javascript:alert(1)', 'Escribe una dirección que empiece con http:// o https://.'],
  ])('does not save when %s is "%s"', (id, value, message) => {
    open();

    type(id, value);
    submit();

    http.expectNone(URL);
    expect(root().textContent).toContain(message);
  });

  it('shows the server message when the save is rejected', () => {
    open();

    submit();
    http.expectOne(URL).flush({ detail: 'Fallo', errors: { CompanyName: ['La razón social es obligatoria.'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(root().querySelector('[role="alert"]')?.textContent).toContain('La razón social es obligatoria.');
    expect(toasts()).toEqual([]);
  });
});
