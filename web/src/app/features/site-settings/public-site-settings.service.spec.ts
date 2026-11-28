import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { PublicSiteSettingsService } from './public-site-settings.service';
import { DEFAULT_PUBLIC_SETTINGS, PublicSiteSettings } from './site-settings.models';

const URL = `${environment.apiUrl}/public/settings`;
const saved: PublicSiteSettings = { ...DEFAULT_PUBLIC_SETTINGS, companyName: 'Mi empresa', contactEmail: 'a@b.test' };

describe('PublicSiteSettingsService', () => {
  let service: PublicSiteSettingsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(PublicSiteSettingsService);
    http = TestBed.inject(HttpTestingController);
  });

  it('starts with the platform name only', () => {
    expect(service.settings().companyName).toBe('ALHECASA');
    expect(service.settings().contactEmail).toBeNull();
  });

  it('asks the API once, however many pages call load()', () => {
    service.load();
    service.load();
    http.expectOne(URL).flush(saved);
    service.load();

    http.expectNone(URL);
    expect(service.settings().companyName).toBe('Mi empresa');
  });

  it('keeps the defaults and tries again on the next call when the request fails', () => {
    service.load();
    http.expectOne(URL).flush({}, { status: 500, statusText: 'Server Error' });
    expect(service.settings().companyName).toBe('ALHECASA');

    service.load();
    http.expectOne(URL).flush(saved);
    expect(service.settings().companyName).toBe('Mi empresa');
  });

  it('shows right away what the administrator just saved, without asking again', () => {
    service.replace(saved);
    service.load();

    http.expectNone(URL);
    expect(service.settings().companyName).toBe('Mi empresa');
  });
});
