import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { PublicSiteSettingsService } from '../../../features/site-settings/public-site-settings.service';
import { formatWhatsApp, whatsAppLink } from '../../../features/site-settings/site-settings.models';
import { ZoneLink, mainOperation, zoneCommands } from '../../../features/zones/zone.models';
import { ZonesService } from '../../../features/zones/zones.service';
import { Logo } from '../logo/logo';
import { PrivacyNoticeModal } from '../privacy-notice/privacy-notice-modal';
import { TermsNoticeModal } from '../terms-notice/terms-notice-modal';

const MAX_ZONES = 6;

interface SocialLink {
  label: string;
  icon: string;
  url: string;
}

/**
 * Pie de página de las páginas públicas: marca y redes, zonas con propiedades, enlaces para anunciantes y los datos de contacto y
 * legales. La razón social, el contacto, el horario y las redes los captura el administrador de plataforma en «Configuración»;
 * lo que no esté capturado no se muestra. Si las zonas no cargan, esa columna no aparece.
 */
@Component({
  selector: 'app-footer',
  imports: [RouterLink, Logo, PrivacyNoticeModal, TermsNoticeModal],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './footer.html',
})
export class Footer implements OnInit {
  private readonly publicSettings = inject(PublicSiteSettingsService);
  private readonly zonesService = inject(ZonesService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly settings = this.publicSettings.settings;
  protected readonly zones = signal<ZoneLink[]>([]);
  protected readonly year = new Date().getFullYear();

  protected readonly privacyOpen = signal(false);
  protected readonly termsOpen = signal(false);

  protected readonly whatsApp = computed(() => {
    const number = this.settings().whatsAppNumber;
    return number ? { text: formatWhatsApp(number), link: whatsAppLink(number) } : null;
  });

  /** Solo las redes con dirección capturada, en un orden fijo. */
  protected readonly socials = computed<SocialLink[]>(() => {
    const s = this.settings();
    const all: (SocialLink | null)[] = [
      s.facebookUrl ? { label: 'Facebook', icon: 'fa-facebook', url: s.facebookUrl } : null,
      s.instagramUrl ? { label: 'Instagram', icon: 'fa-instagram', url: s.instagramUrl } : null,
      s.xUrl ? { label: 'X (Twitter)', icon: 'fa-x-twitter', url: s.xUrl } : null,
      s.youTubeUrl ? { label: 'YouTube', icon: 'fa-youtube', url: s.youTubeUrl } : null,
    ];
    return all.filter((link): link is SocialLink => link !== null);
  });

  protected readonly hasContact = computed(() => {
    const s = this.settings();
    return !!(s.contactEmail || s.whatsAppNumber || s.supportHours || s.address);
  });

  ngOnInit(): void {
    this.publicSettings.load();
    this.zonesService
      .top(MAX_ZONES)
      .pipe(
        catchError(() => of([] as ZoneLink[])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((zones) => this.zones.set(zones));
  }

  protected commands(zone: ZoneLink): string[] {
    return zoneCommands(mainOperation(zone), zone.citySlug, zone.neighborhoodSlug);
  }

  protected label(zone: ZoneLink): string {
    return zone.neighborhoodSlug ? `${zone.name}, ${zone.cityName}` : zone.name;
  }
}
