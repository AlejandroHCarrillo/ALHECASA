import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { ToastService } from '../../../shared/services/toast.service';
import { resolveApiError } from '../../../shared/utils/api-error';
import { notBlankValidator, webAddressValidator } from '../../agency-profile/agency-profile-modal/agency-profile-modal';
import { PublicSiteSettingsService } from '../public-site-settings.service';
import { SITE_SETTINGS_LIMITS, SaveSiteSettingsRequest, SiteSettings, digitsOf } from '../site-settings.models';
import { SiteSettingsService } from '../site-settings.service';

/** Vacío o un número de 10 a 15 dígitos (con la clave del país); se aceptan +, espacios, guiones y paréntesis. */
export function whatsAppValidator(control: AbstractControl<string>): ValidationErrors | null {
  const value = (control.value ?? '').trim();
  if (!value) {
    return null;
  }

  const digits = digitsOf(value).length;
  const valid =
    /^[\d\s+\-()]+$/.test(value) && digits >= SITE_SETTINGS_LIMITS.whatsAppMinDigits && digits <= SITE_SETTINGS_LIMITS.whatsAppMaxDigits;
  return valid ? null : { whatsApp: true };
}

type TextField = Exclude<keyof SaveSiteSettingsRequest, 'companyName'>;

/**
 * «Configuración» del administrador de plataforma: los datos de la empresa que se muestran en el pie de página de las páginas
 * públicas. Lo que se deje vacío no se muestra.
 */
@Component({
  selector: 'app-site-settings-page',
  imports: [DatePipe, ReactiveFormsModule, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './site-settings-page.html',
})
export class SiteSettingsPage implements OnInit {
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly service = inject(SiteSettingsService);
  private readonly publicSettings = inject(PublicSiteSettingsService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly limits = SITE_SETTINGS_LIMITS;

  protected readonly networks: { control: 'facebookUrl' | 'instagramUrl' | 'xUrl' | 'youTubeUrl'; label: string; placeholder: string }[] = [
    { control: 'facebookUrl', label: 'Facebook', placeholder: 'https://www.facebook.com/tu-pagina' },
    { control: 'instagramUrl', label: 'Instagram', placeholder: 'https://www.instagram.com/tu-cuenta' },
    { control: 'xUrl', label: 'X (Twitter)', placeholder: 'https://x.com/tu-cuenta' },
    { control: 'youTubeUrl', label: 'YouTube', placeholder: 'https://www.youtube.com/@tu-canal' },
  ];

  protected readonly loading = signal(true);
  /** El formulario solo se muestra si la configuración cargó: así no se pueden sobrescribir datos buenos con un formulario vacío. */
  protected readonly loaded = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly updatedAt = signal<string | null>(null);

  protected readonly form = this.fb.group({
    companyName: ['', [notBlankValidator, Validators.maxLength(SITE_SETTINGS_LIMITS.companyName)]],
    address: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.address)]],
    contactEmail: ['', [Validators.email, Validators.maxLength(SITE_SETTINGS_LIMITS.email)]],
    privacyEmail: ['', [Validators.email, Validators.maxLength(SITE_SETTINGS_LIMITS.email)]],
    whatsAppNumber: ['', [whatsAppValidator]],
    supportHours: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.supportHours)]],
    facebookUrl: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.socialUrl), webAddressValidator]],
    instagramUrl: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.socialUrl), webAddressValidator]],
    xUrl: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.socialUrl), webAddressValidator]],
    youTubeUrl: ['', [Validators.maxLength(SITE_SETTINGS_LIMITS.socialUrl), webAddressValidator]],
  });

  ngOnInit(): void {
    this.service
      .get()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (settings) => {
          this.fill(settings);
          this.loaded.set(true);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.error.set(resolveApiError(err));
        },
      });
  }

  protected hasError(control: keyof SaveSiteSettingsRequest): boolean {
    const c = this.form.controls[control];
    return c.touched && c.invalid;
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);

    this.service
      .update(this.toRequest())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (saved) => {
          this.submitting.set(false);
          this.fill(saved);
          // El pie de página de esta misma sesión muestra los datos nuevos sin recargar. El correo de privacidad cae al de contacto.
          this.publicSettings.replace({
            companyName: saved.companyName,
            contactEmail: saved.contactEmail,
            privacyEmail: saved.privacyEmail ?? saved.contactEmail,
            whatsAppNumber: saved.whatsAppNumber,
            supportHours: saved.supportHours,
            address: saved.address,
            facebookUrl: saved.facebookUrl,
            instagramUrl: saved.instagramUrl,
            xUrl: saved.xUrl,
            youTubeUrl: saved.youTubeUrl,
          });
          this.toast.success('Configuración guardada correctamente.');
        },
        error: (err: unknown) => {
          this.submitting.set(false);
          this.error.set(resolveApiError(err));
        },
      });
  }

  private fill(settings: SiteSettings): void {
    this.form.setValue({
      companyName: settings.companyName,
      address: settings.address ?? '',
      contactEmail: settings.contactEmail ?? '',
      privacyEmail: settings.privacyEmail ?? '',
      whatsAppNumber: settings.whatsAppNumber ?? '',
      supportHours: settings.supportHours ?? '',
      facebookUrl: settings.facebookUrl ?? '',
      instagramUrl: settings.instagramUrl ?? '',
      xUrl: settings.xUrl ?? '',
      youTubeUrl: settings.youTubeUrl ?? '',
    });
    this.form.markAsPristine();
    this.updatedAt.set(settings.updatedAt);
  }

  private toRequest(): SaveSiteSettingsRequest {
    const v = this.form.getRawValue();
    const optional = (field: TextField): string | null => v[field].trim() || null;
    return {
      companyName: v.companyName.trim(),
      address: optional('address'),
      contactEmail: optional('contactEmail'),
      privacyEmail: optional('privacyEmail'),
      whatsAppNumber: optional('whatsAppNumber'),
      supportHours: optional('supportHours'),
      facebookUrl: optional('facebookUrl'),
      instagramUrl: optional('instagramUrl'),
      xUrl: optional('xUrl'),
      youTubeUrl: optional('youTubeUrl'),
    };
  }
}
