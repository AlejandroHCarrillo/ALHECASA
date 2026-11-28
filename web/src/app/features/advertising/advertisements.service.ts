import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../shared/models/paged-result';
import { Advertisement, SaveAdvertisementRequest } from './advertisement.models';

/** Administración de los anuncios de la barra lateral (solo el administrador de plataforma). */
@Injectable({ providedIn: 'root' })
export class AdvertisementsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/advertisements`;

  getPaged(search: string, page: number, pageSize: number): Observable<PagedResult<Advertisement>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<PagedResult<Advertisement>>(this.url, { params });
  }

  create(request: SaveAdvertisementRequest): Observable<Advertisement> {
    return this.http.post<Advertisement>(this.url, request);
  }

  update(id: string, request: SaveAdvertisementRequest): Observable<Advertisement> {
    return this.http.put<Advertisement>(`${this.url}/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  setImage(id: string, file: File): Observable<Advertisement> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.put<Advertisement>(`${this.url}/${id}/image`, form);
  }

  removeImage(id: string): Observable<Advertisement> {
    return this.http.delete<Advertisement>(`${this.url}/${id}/image`);
  }
}
