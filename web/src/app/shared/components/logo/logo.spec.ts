import { TestBed } from '@angular/core/testing';
import { Logo } from './logo';

describe('Logo', () => {
  const render = (inputs: Record<string, unknown> = {}) => {
    const fixture = TestBed.createComponent(Logo);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const mark = (el: HTMLElement) => el.querySelector('img') as HTMLImageElement;

  it('uses the brand mark on the main variant', () => {
    const el = render();

    expect(mark(el).getAttribute('src')).toBe('/images/logo.png');
    expect(el.textContent).toContain('ALHECASA');
    expect(el.textContent).not.toContain('El lugar donde comienza tu historia.');
  });

  it('uses the white mark on the negative variant, for blue backgrounds', () => {
    const el = render({ negative: true });

    expect(mark(el).getAttribute('src')).toBe('/images/logo-negative.png');
    expect(el.querySelector('.text-white')).not.toBeNull();
  });

  it('shows only the mark when collapsed, and names the brand for screen readers', () => {
    const el = render({ markOnly: true });

    expect(el.textContent).not.toContain('ALHECASA');
    expect(mark(el).getAttribute('alt')).toBe('ALHECASA');
    expect(mark(el).getAttribute('aria-hidden')).toBeNull();
  });

  it('hides the mark from screen readers when the name is shown next to it', () => {
    const el = render();

    expect(mark(el).getAttribute('alt')).toBe('');
    expect(mark(el).getAttribute('aria-hidden')).toBe('true');
  });

  it('is as tall as the name, in every size', () => {
    expect(mark(render({ size: 'sm' })).style.height).toBe('28px');
    expect(mark(render()).style.height).toBe('36px');
    expect(mark(render({ size: 'lg' })).style.height).toBe('52px');
  });

  it('shows the tagline when asked', () => {
    expect(render({ tagline: true }).textContent).toContain('El lugar donde comienza tu historia.');
  });
});
