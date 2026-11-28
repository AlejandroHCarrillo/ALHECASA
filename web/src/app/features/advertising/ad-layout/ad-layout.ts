import { isPlatformBrowser } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  PLATFORM_ID,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { AdPlacement, PublicAdvertisement, adImageUrl } from '../advertisement.models';
import { AdsService } from '../ads.service';

/** Ancho (en píxeles) desde el cual hay lugar para la barra de publicidad: el punto `lg` de Tailwind. */
export const AD_SIDEBAR_MIN_WIDTH = 1024;

/**
 * Pone una barra lateral derecha de publicidad junto al contenido de una página. El contenido va dentro de la etiqueta
 * (proyectado) y es un contenedor (`@container`): las cuadrículas de adentro deben usar las variantes `@xl:`, `@3xl:`… de Tailwind
 * y no `sm:`/`lg:`, porque el espacio que les queda depende de si la barra se muestra.
 *
 * - En pantallas angostas (menos de `minWidth`, 1024 px por omisión) no se muestra y ni siquiera se piden los anuncios, para no contar vistas que nadie vio.
 * - Si la página no tiene anuncios vigentes (o la solicitud falla), no se reserva espacio: el contenido ocupa todo el ancho.
 * - Cada anuncio se cuenta como visto una sola vez por página abierta y como clic cada vez que se pulsa.
 * - Los enlaces se abren en una pestaña nueva con `rel="noopener noreferrer sponsored"`; la dirección sale tal cual de la API,
 *   que solo acepta http/https.
 */
@Component({
  selector: 'app-ad-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ad-layout.html',
})
export class AdLayout {
  private readonly adsService = inject(AdsService);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly destroyRef = inject(DestroyRef);

  /** La página donde se pone la barra; define qué anuncios se piden. */
  readonly placement = input.required<AdPlacement>();

  /** Ancho mínimo de la ventana (en píxeles) para mostrar la barra. Las pantallas con menú lateral piden más. */
  readonly minWidth = input(AD_SIDEBAR_MIN_WIDTH);

  protected readonly ads = signal<PublicAdvertisement[]>([]);
  /** Si la ventana es lo bastante ancha para la barra. */
  protected readonly wide = signal(false);

  private loadedFor: AdPlacement | null = null;
  private destroyed = false;

  constructor() {
    this.destroyRef.onDestroy(() => (this.destroyed = true));

    // Se vuelve a pedir si la misma instancia cambia de página.
    effect(() => {
      this.placement();
      this.loadedFor = null;
      untracked(() => {
        this.ads.set([]);
        this.loadIfNeeded();
      });
    });

    // Sigue el ancho de la ventana (y su ancho mínimo), que puede cambiar al girar o redimensionar.
    effect((onCleanup) => {
      if (!isPlatformBrowser(this.platformId) || typeof matchMedia !== 'function') {
        return;
      }

      const query = matchMedia(`(min-width: ${this.minWidth()}px)`);
      const onChange = (): void => {
        this.wide.set(query.matches);
        this.loadIfNeeded();
      };
      untracked(onChange);
      query.addEventListener('change', onChange);
      onCleanup(() => query.removeEventListener('change', onChange));
    });
  }

  protected imageUrl(ad: PublicAdvertisement): string {
    return adImageUrl(ad.id);
  }

  protected trackClick(ad: PublicAdvertisement): void {
    this.adsService.registerClick(ad.id).subscribe({ error: () => undefined });
  }

  private loadIfNeeded(): void {
    const placement = this.placement();
    if (!this.wide() || this.loadedFor === placement) {
      return;
    }

    this.loadedFor = placement;
    this.adsService.list(placement).subscribe({
      next: (ads) => {
        if (this.destroyed || this.loadedFor !== placement) {
          return;
        }

        this.ads.set(ads);
        if (ads.length > 0) {
          this.adsService.registerViews(ads.map((ad) => ad.id)).subscribe({ error: () => undefined });
        }
      },
      // Sin anuncios la página funciona igual: no se avisa del error.
      error: () => undefined,
    });
  }
}
