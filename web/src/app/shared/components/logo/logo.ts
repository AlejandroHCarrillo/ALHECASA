import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

type LogoSize = 'sm' | 'md' | 'lg';

/**
 * Logo de ALHECASA: el isotipo (casa con cinta, de `public/images`) y el nombre en Manrope.
 * `negative` es la variante blanca para fondo azul; sin ella, la variante principal para fondo claro.
 */
@Component({
  selector: 'app-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="inline-flex flex-col" [class.items-center]="markOnly()">
      <span class="inline-flex items-center gap-2" [class]="textColor()">
        <img
          [src]="markSrc()"
          [style.height.px]="markPx()"
          [attr.alt]="markOnly() ? 'ALHECASA' : ''"
          [attr.aria-hidden]="markOnly() ? null : 'true'"
          class="w-auto shrink-0"
          width="auto"
        />
        @if (!markOnly()) {
          <span class="font-display font-extrabold uppercase leading-none tracking-tight" [class]="textSize()">ALHECASA</span>
        }
      </span>
      @if (tagline() && !markOnly()) {
        <span class="mt-1 text-sm" [class]="negative() ? 'text-white/70' : 'text-base-content/60'">
          El lugar donde comienza tu historia.
        </span>
      }
    </span>
  `,
})
export class Logo {
  readonly negative = input(false);
  readonly markOnly = input(false);
  readonly tagline = input(false);
  readonly size = input<LogoSize>('md');

  protected readonly markSrc = computed(() => (this.negative() ? '/images/logo-negative.png' : '/images/logo.png'));
  protected readonly textColor = computed(() => (this.negative() ? 'text-white' : 'text-secondary'));
  /**
   * Alto del isotipo en píxeles, a la altura del texto. Va como estilo en línea: el reset de Tailwind fija `height: auto`
   * en las imágenes y anula el atributo `height`.
   */
  protected readonly markPx = computed(() => ({ sm: 28, md: 36, lg: 52 })[this.size()]);
  protected readonly textSize = computed(() => ({ sm: 'text-xl', md: 'text-2xl', lg: 'text-4xl' })[this.size()]);
}
