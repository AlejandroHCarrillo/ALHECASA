import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Modal } from '../modal/modal';

/**
 * Términos y condiciones en una ventana modal. Solo informa: no pide aceptar nada, se cierra con «Entendido», Esc o el fondo.
 * El padre lo crea con @if y lo destruye al recibir (closed).
 */
@Component({
  selector: 'app-terms-notice-modal',
  imports: [Modal],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './terms-notice-modal.html',
})
export class TermsNoticeModal {
  /** Razón social que aparece como responsable del servicio. */
  readonly companyName = input('ALHECASA');

  readonly closed = output<void>();
}
