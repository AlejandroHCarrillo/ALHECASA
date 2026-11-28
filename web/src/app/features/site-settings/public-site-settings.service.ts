import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { catchError, of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { DEFAULT_PUBLIC_SETTINGS, PublicSiteSettings } from './site-settings.models';

/**
 * Los datos del pie de página (razón social, contacto, redes). Se piden una sola vez por visita y se comparten entre las páginas;
 * si la carga falla, el pie de página se queda con el nombre de la plataforma, sin mostrar ningún error.
 */
@Injectable({ providedIn: 'root' })
export class PublicSiteSettingsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/public/settings`;
  private readonly _settings = signal<PublicSiteSettings>(DEFAULT_PUBLIC_SETTINGS);
  private requested = false;

  readonly settings = this._settings.asReadonly();

  /** Pide la configuración si todavía no se ha pedido. Es seguro llamarlo desde cada página. */
  load(): void {
    if (this.requested) {
      return;
    }

    this.requested = true;
    this.http
      .get<PublicSiteSettings>(this.url)
      .pipe(catchError(() => of(null)))
      .subscribe((settings) => {
        if (settings) {
          this._settings.set(settings);
        } else {
          // Si falló, se vuelve a intentar en la próxima página.
          this.requested = false;
        }
      });
  }

  /** Pone los datos recién guardados por el administrador, para que el pie de página los muestre sin recargar. */
  replace(settings: PublicSiteSettings): void {
    this._settings.set(settings);
    this.requested = true;
  }
}
