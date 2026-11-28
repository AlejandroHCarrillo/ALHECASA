import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { SaveSiteSettingsRequest, SiteSettings } from './site-settings.models';

/** Configuración del sitio: la lee y la edita el administrador de plataforma. */
@Injectable({ providedIn: 'root' })
export class SiteSettingsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/settings`;

  get(): Observable<SiteSettings> {
    return this.http.get<SiteSettings>(this.url);
  }

  update(request: SaveSiteSettingsRequest): Observable<SiteSettings> {
    return this.http.put<SiteSettings>(this.url, request);
  }
}
