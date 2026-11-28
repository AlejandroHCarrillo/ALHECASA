import { TestBed } from '@angular/core/testing';
import { PrivacyNoticeModal } from './privacy-notice-modal';

describe('PrivacyNoticeModal', () => {
  const render = (contactEmail?: string | null) => {
    HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
    const fixture = TestBed.createComponent(PrivacyNoticeModal);
    if (contactEmail !== undefined) {
      fixture.componentRef.setInput('contactEmail', contactEmail);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('tells where to exercise the ARCO rights when an email is given', () => {
    const root = render('privacidad@empresa.example');

    const contact = root.querySelector('[data-testid="privacy-contact"]');
    expect(contact?.textContent).toContain('privacidad@empresa.example');
    expect(contact?.querySelector('a')?.getAttribute('href')).toBe('mailto:privacidad@empresa.example');
  });

  it.each([undefined, null])('shows no contact line when the email is %s', (email) => {
    expect(render(email).querySelector('[data-testid="privacy-contact"]')).toBeNull();
  });
});
