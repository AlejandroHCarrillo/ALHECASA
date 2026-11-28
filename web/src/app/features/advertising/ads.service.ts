import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AdPlacement, PublicAdvertisement } from './advertisement.models';

/** Los anuncios que ve un visitante (con o sin sesión) y el conteo de sus vistas y clics. */
@Injectable({ providedIn: 'root' })
export class AdsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/public/ads`;

  /** Los anuncios que se muestran hoy en una página, por orden de aparición. */
  list(placement: AdPlacement): Observable<PublicAdvertisement[]> {
    return this.http.get<PublicAdvertisement[]>(this.url, { params: new HttpParams().set('placement', placement) });
  }

  /** Avisa que estos anuncios se acaban de mostrar. */
  registerViews(ids: string[]): Observable<void> {
    return this.http.post<void>(`${this.url}/views`, { ids });
  }

  /** Avisa que alguien pulsó el anuncio. */
  registerClick(id: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/click`, null);
  }
}
