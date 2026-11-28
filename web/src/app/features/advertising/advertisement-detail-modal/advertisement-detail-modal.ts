import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Modal } from '../../../shared/components/modal/modal';
import {
  AD_PLACEMENT_LABELS,
  AD_STATUS_BADGES,
  AD_STATUS_LABELS,
  Advertisement,
  adImageUrl,
} from '../advertisement.models';

/** Modal de solo lectura con el anuncio, su vigencia y sus cifras. */
@Component({
  selector: 'app-advertisement-detail-modal',
  imports: [Modal, DatePipe, DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-modal title="Detalle del anuncio" boxClass="max-w-2xl" (closed)="closed.emit()">
      <div class="space-y-4">
        @if (advertisement().hasImage) {
          <img [src]="imageUrl()" alt="Imagen del anuncio" class="aspect-video w-full max-w-sm rounded-box object-cover" />
        }

        <dl class="grid grid-cols-1 gap-x-6 gap-y-3 sm:grid-cols-2">
          <div class="sm:col-span-2">
            <dt class="text-xs uppercase text-base-content/60">Título</dt>
            <dd class="font-medium break-words">{{ advertisement().title }}</dd>
          </div>
          <div class="sm:col-span-2">
            <dt class="text-xs uppercase text-base-content/60">Texto</dt>
            <dd class="break-words">{{ advertisement().text ?? '—' }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Botón</dt>
            <dd class="break-words">{{ advertisement().buttonLabel }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Enlace</dt>
            <dd class="break-all">
              <a class="link link-primary" [href]="advertisement().targetUrl" target="_blank" rel="noopener noreferrer">{{ advertisement().targetUrl }}</a>
            </dd>
          </div>
          <div class="sm:col-span-2">
            <dt class="text-xs uppercase text-base-content/60">Páginas</dt>
            <dd class="flex flex-wrap gap-1 pt-1">
              @for (placement of advertisement().placements; track placement) {
                <span class="badge badge-outline">{{ placementLabels[placement] }}</span>
              }
            </dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Estado</dt>
            <dd>
              <span class="badge" [class]="statusBadges[advertisement().status]">{{ statusLabels[advertisement().status] }}</span>
            </dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Orden</dt>
            <dd>{{ advertisement().sortOrder }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Inicia</dt>
            <dd>{{ advertisement().startsOn ? (advertisement().startsOn | date: 'dd/MM/yyyy') : 'Sin fecha de inicio' }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Termina</dt>
            <dd>{{ advertisement().endsOn ? (advertisement().endsOn | date: 'dd/MM/yyyy') : 'No vence' }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Vistas</dt>
            <dd data-testid="views">{{ advertisement().viewCount | number }}</dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Clics</dt>
            <dd data-testid="clicks">
              {{ advertisement().clickCount | number }}
              @if (advertisement().viewCount > 0) {
                <span class="text-base-content/60">({{ clickRate() | number: '1.0-1' }} % de las vistas)</span>
              }
            </dd>
          </div>
          <div>
            <dt class="text-xs uppercase text-base-content/60">Alta</dt>
            <dd>{{ advertisement().createdAt | date: 'dd/MM/yyyy HH:mm' }}</dd>
          </div>
        </dl>

        <p class="text-xs text-base-content/60">
          Las vistas y los clics son aproximados: se cuentan por página abierta y no se descartan robots ni visitas repetidas.
        </p>
      </div>

      <div class="modal-action">
        <button type="button" class="btn" (click)="closed.emit()">Cerrar</button>
        <button type="button" class="btn btn-warning" (click)="edit.emit()">
          <i class="fa-solid fa-pen" aria-hidden="true"></i>
          Editar
        </button>
      </div>
    </app-modal>
  `,
})
export class AdvertisementDetailModal {
  readonly advertisement = input.required<Advertisement>();
  readonly closed = output<void>();
  readonly edit = output<void>();

  protected readonly placementLabels = AD_PLACEMENT_LABELS;
  protected readonly statusLabels = AD_STATUS_LABELS;
  protected readonly statusBadges = AD_STATUS_BADGES;

  protected readonly imageUrl = computed(() => adImageUrl(this.advertisement().id, Date.now()));

  protected readonly clickRate = computed(() => {
    const ad = this.advertisement();
    return ad.viewCount > 0 ? (ad.clickCount / ad.viewCount) * 100 : 0;
  });
}
