import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap, tap } from 'rxjs';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { Modal } from '../../../shared/components/modal/modal';
import { Paginator } from '../../../shared/components/paginator/paginator';
import { PagedResult } from '../../../shared/models/paged-result';
import { ToastService } from '../../../shared/services/toast.service';
import { resolveApiError } from '../../../shared/utils/api-error';
import { AdvertisementDetailModal } from '../advertisement-detail-modal/advertisement-detail-modal';
import { AdvertisementFormModal } from '../advertisement-form-modal/advertisement-form-modal';
import {
  AD_PLACEMENT_LABELS,
  AD_PLACEMENT_SHORT_LABELS,
  AD_STATUS_BADGES,
  AD_STATUS_LABELS,
  Advertisement,
  adImageUrl,
} from '../advertisement.models';
import { AdvertisementsService } from '../advertisements.service';

const PAGE_SIZE = 10;

/** Catálogo de anuncios de la barra lateral derecha (solo el administrador de plataforma). */
@Component({
  selector: 'app-advertisement-list',
  imports: [
    ReactiveFormsModule,
    DatePipe,
    DecimalPipe,
    ErrorAlert,
    Modal,
    Paginator,
    AdvertisementFormModal,
    AdvertisementDetailModal,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './advertisement-list.html',
})
export class AdvertisementList implements OnInit {
  private readonly service = inject(AdvertisementsService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly pageSize = PAGE_SIZE;
  protected readonly statusLabels = AD_STATUS_LABELS;
  protected readonly statusBadges = AD_STATUS_BADGES;
  protected readonly placementLabels = AD_PLACEMENT_LABELS;
  protected readonly placementShortLabels = AD_PLACEMENT_SHORT_LABELS;

  protected readonly searchControl = new FormControl('', { nonNullable: true });
  protected readonly result = signal<PagedResult<Advertisement> | null>(null);
  protected readonly loading = signal(false);
  protected readonly listError = signal<string | null>(null);

  // Estado de los modales
  protected readonly showForm = signal(false);
  protected readonly formAd = signal<Advertisement | null>(null);
  protected readonly showDetail = signal(false);
  protected readonly detailAd = signal<Advertisement | null>(null);
  protected readonly deleteTarget = signal<Advertisement | null>(null);
  protected readonly deleting = signal(false);
  protected readonly deleteError = signal<string | null>(null);
  /** Anuncio cuyo estado se está cambiando desde la lista. */
  protected readonly togglingId = signal<string | null>(null);

  private page = 1;
  private readonly reload$ = new Subject<void>();

  constructor() {
    // switchMap descarta respuestas viejas si se sigue escribiendo o cambiando de página.
    this.reload$
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.listError.set(null);
        }),
        switchMap(() =>
          this.service.getPaged(this.searchControl.value, this.page, PAGE_SIZE).pipe(
            catchError((err: unknown) => {
              this.listError.set(resolveApiError(err));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.loading.set(false);
        if (result) {
          this.result.set(result);
        }
      });

    // Búsqueda con debounce de 300 ms.
    this.searchControl.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.page = 1;
        this.reload$.next();
      });
  }

  ngOnInit(): void {
    this.reload$.next();
  }

  protected goToPage(page: number): void {
    this.page = page;
    this.reload$.next();
  }

  protected thumbnail(ad: Advertisement): string {
    return adImageUrl(ad.id, Date.parse(ad.updatedAt ?? ad.createdAt));
  }

  // --- Detalle (solo lectura) ---
  protected openDetail(ad: Advertisement): void {
    this.detailAd.set(ad);
    this.showDetail.set(true);
  }

  protected closeDetail(): void {
    this.showDetail.set(false);
    this.detailAd.set(null);
  }

  protected editFromDetail(): void {
    const ad = this.detailAd();
    this.closeDetail();
    if (ad) {
      this.openForm(ad);
    }
  }

  // --- Alta / edición ---
  protected openForm(ad: Advertisement | null): void {
    this.formAd.set(ad);
    this.showForm.set(true);
  }

  protected closeForm(): void {
    this.showForm.set(false);
    this.formAd.set(null);
    // Un guardado a medias (se guardó el anuncio pero falló la imagen) deja la lista vieja: se vuelve a leer siempre.
    this.reload$.next();
  }

  protected onSaved(message: string): void {
    const wasCreate = this.formAd() === null;
    this.showForm.set(false);
    this.formAd.set(null);
    this.toast.success(message);
    if (wasCreate) {
      this.page = 1;
    }
    this.reload$.next();
  }

  // --- Activar o desactivar sin abrir el formulario ---
  protected toggleActive(ad: Advertisement): void {
    this.togglingId.set(ad.id);
    this.listError.set(null);

    this.service
      .update(ad.id, {
        title: ad.title,
        text: ad.text,
        buttonLabel: ad.buttonLabel,
        targetUrl: ad.targetUrl,
        placements: ad.placements,
        sortOrder: ad.sortOrder,
        startsOn: ad.startsOn,
        endsOn: ad.endsOn,
        isActive: !ad.isActive,
      })
      .subscribe({
        next: (updated) => {
          this.togglingId.set(null);
          this.toast.success(updated.isActive ? 'Anuncio activado.' : 'Anuncio desactivado.');
          this.reload$.next();
        },
        error: (err: unknown) => {
          this.togglingId.set(null);
          this.listError.set(resolveApiError(err));
        },
      });
  }

  // --- Eliminación (lógica) ---
  protected askDelete(ad: Advertisement): void {
    this.deleteError.set(null);
    this.deleteTarget.set(ad);
  }

  protected cancelDelete(): void {
    this.deleteTarget.set(null);
    this.deleteError.set(null);
  }

  protected confirmDelete(): void {
    const target = this.deleteTarget();
    if (!target) {
      return;
    }

    this.deleting.set(true);
    this.deleteError.set(null);

    this.service.delete(target.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.deleteTarget.set(null);
        this.toast.success('Anuncio eliminado correctamente.');

        // Si se eliminó el último registro de la página, regresa a la anterior.
        if (this.result()?.items.length === 1 && this.page > 1) {
          this.page--;
        }
        this.reload$.next();
      },
      error: (err: unknown) => {
        this.deleting.set(false);
        this.deleteError.set(resolveApiError(err));
      },
    });
  }
}
