import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Observable, of, switchMap, tap } from 'rxjs';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { Modal } from '../../../shared/components/modal/modal';
import { resolveApiError } from '../../../shared/utils/api-error';
import { notBlankValidator, webAddressValidator } from '../../agency-profile/agency-profile-modal/agency-profile-modal';
import {
  AD_IMAGE_LIMITS,
  AD_PLACEMENTS,
  AD_PLACEMENT_LABELS,
  ADVERTISEMENT_LIMITS,
  AdPlacement,
  Advertisement,
  SaveAdvertisementRequest,
  adImageUrl,
} from '../advertisement.models';
import { AdvertisementsService } from '../advertisements.service';

/** La fecha de fin no puede ser anterior a la de inicio (las fechas «aaaa-mm-dd» se comparan como texto). */
export function dateRangeValidator(group: AbstractControl): ValidationErrors | null {
  const start = group.get('startsOn')?.value as string | null;
  const end = group.get('endsOn')?.value as string | null;
  return start && end && end < start ? { dateRange: true } : null;
}

/** Imagen elegida en el equipo que todavía no se sube. */
interface StagedImage {
  file: File;
  preview: string;
}

/**
 * Modal para crear (`advertisement` = null) y editar un anuncio. Guarda los datos y después, si cambió, la imagen. Si la imagen
 * falla, el anuncio ya quedó guardado: un segundo intento actualiza ese mismo anuncio en lugar de crear otro.
 */
@Component({
  selector: 'app-advertisement-form-modal',
  imports: [ReactiveFormsModule, Modal, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './advertisement-form-modal.html',
})
export class AdvertisementFormModal implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly service = inject(AdvertisementsService);

  readonly advertisement = input<Advertisement | null>(null);
  readonly saved = output<string>();
  readonly cancelled = output<void>();

  protected readonly limits = ADVERTISEMENT_LIMITS;
  protected readonly placements = AD_PLACEMENTS;
  protected readonly placementLabels = AD_PLACEMENT_LABELS;
  protected readonly acceptTypes = AD_IMAGE_LIMITS.acceptedTypes.join(',');

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly selectedPlacements = signal<AdPlacement[]>([]);
  protected readonly placementsTouched = signal(false);

  /** La imagen guardada se muestra mientras no se quite ni se reemplace. */
  protected readonly savedImageUrl = signal<string | null>(null);
  protected readonly staged = signal<StagedImage | null>(null);
  protected readonly removeImage = signal(false);
  protected readonly imageProblem = signal<string | null>(null);

  protected readonly form = this.fb.group(
    {
      title: ['', [notBlankValidator, Validators.maxLength(ADVERTISEMENT_LIMITS.title)]],
      text: ['', [Validators.maxLength(ADVERTISEMENT_LIMITS.text)]],
      buttonLabel: ['', [notBlankValidator, Validators.maxLength(ADVERTISEMENT_LIMITS.buttonLabel)]],
      targetUrl: ['', [notBlankValidator, Validators.maxLength(ADVERTISEMENT_LIMITS.targetUrl), webAddressValidator]],
      sortOrder: [0, [Validators.required, Validators.min(0), Validators.max(ADVERTISEMENT_LIMITS.maxSortOrder), Validators.pattern(/^\d+$/)]],
      startsOn: [''],
      endsOn: [''],
      isActive: [true],
    },
    { validators: dateRangeValidator },
  );

  /** El anuncio que ya existe: el que se editó o el que se creó en un intento anterior que falló a medias. */
  private current: Advertisement | null = null;

  ngOnInit(): void {
    const ad = this.advertisement();
    this.current = ad;

    if (ad) {
      this.form.setValue({
        title: ad.title,
        text: ad.text ?? '',
        buttonLabel: ad.buttonLabel,
        targetUrl: ad.targetUrl,
        sortOrder: ad.sortOrder,
        startsOn: ad.startsOn ?? '',
        endsOn: ad.endsOn ?? '',
        isActive: ad.isActive,
      });
      this.selectedPlacements.set([...ad.placements]);
      this.savedImageUrl.set(ad.hasImage ? adImageUrl(ad.id, Date.now()) : null);
    } else {
      this.form.patchValue({ buttonLabel: 'Conocer más' });
    }
  }

  ngOnDestroy(): void {
    this.clearStaged();
  }

  protected hasError(control: 'title' | 'text' | 'buttonLabel' | 'targetUrl' | 'sortOrder'): boolean {
    const c = this.form.controls[control];
    return c.touched && c.invalid;
  }

  protected isEdit(): boolean {
    return this.current !== null;
  }

  protected isSelected(placement: AdPlacement): boolean {
    return this.selectedPlacements().includes(placement);
  }

  protected togglePlacement(placement: AdPlacement, checked: boolean): void {
    this.placementsTouched.set(true);
    const without = this.selectedPlacements().filter((p) => p !== placement);
    this.selectedPlacements.set(checked ? AD_PLACEMENTS.filter((p) => p === placement || without.includes(p)) : without);
  }

  /** Lo que se muestra como imagen ahora: la recién elegida, la guardada, o ninguna. */
  protected currentImage(): string | null {
    return this.staged()?.preview || (this.removeImage() ? null : this.savedImageUrl());
  }

  protected onImageSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = ''; // permite elegir de nuevo el mismo archivo
    if (!file) {
      return;
    }

    if (!(AD_IMAGE_LIMITS.acceptedTypes as readonly string[]).includes(file.type)) {
      this.imageProblem.set(`"${file.name}" no es una imagen JPG, PNG o WebP.`);
      return;
    }

    if (file.size > AD_IMAGE_LIMITS.maxBytes) {
      this.imageProblem.set(`"${file.name}" pesa más de ${AD_IMAGE_LIMITS.maxBytes / (1024 * 1024)} MB.`);
      return;
    }

    this.imageProblem.set(null);
    this.clearStaged();
    this.staged.set({ file, preview: typeof URL.createObjectURL === 'function' ? URL.createObjectURL(file) : '' });
    this.removeImage.set(false);
  }

  protected discardImage(): void {
    this.imageProblem.set(null);
    if (this.staged()) {
      this.clearStaged();
      return;
    }

    this.removeImage.set(true);
  }

  protected submit(): void {
    this.placementsTouched.set(true);
    if (this.form.invalid || this.selectedPlacements().length === 0) {
      this.form.markAllAsTouched();
      return;
    }

    const request = this.toRequest();
    const existing = this.current;
    const save$ = existing ? this.service.update(existing.id, request) : this.service.create(request);

    this.submitting.set(true);
    this.error.set(null);

    save$
      .pipe(
        tap((ad) => (this.current = ad)),
        switchMap((ad) => this.applyImage(ad)),
      )
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.saved.emit(existing ? 'Anuncio actualizado correctamente.' : 'Anuncio creado correctamente.');
        },
        error: (err: unknown) => {
          this.submitting.set(false);
          const message = resolveApiError(err);
          // Si ya se guardó el anuncio, lo que falló fue la imagen: se avisa para que no se repita todo el trabajo.
          this.error.set(this.current !== existing ? `El anuncio se guardó, pero la imagen no: ${message}` : message);
        },
      });
  }

  private applyImage(saved: Advertisement): Observable<Advertisement> {
    const staged = this.staged();
    if (staged) {
      return this.service.setImage(saved.id, staged.file);
    }

    return this.removeImage() && saved.hasImage ? this.service.removeImage(saved.id) : of(saved);
  }

  private toRequest(): SaveAdvertisementRequest {
    const v = this.form.getRawValue();
    return {
      title: v.title.trim(),
      text: v.text.trim() || null,
      buttonLabel: v.buttonLabel.trim(),
      targetUrl: v.targetUrl.trim(),
      placements: this.selectedPlacements(),
      sortOrder: Number(v.sortOrder),
      startsOn: v.startsOn || null,
      endsOn: v.endsOn || null,
      isActive: v.isActive,
    };
  }

  private clearStaged(): void {
    const staged = this.staged();
    if (staged?.preview && typeof URL.revokeObjectURL === 'function') {
      URL.revokeObjectURL(staged.preview);
    }

    this.staged.set(null);
  }
}
