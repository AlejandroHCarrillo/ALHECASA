import { digitsOf, formatWhatsApp, whatsAppLink } from './site-settings.models';

describe('site settings helpers', () => {
  it('keeps only the digits of a number', () => {
    expect(digitsOf('+52 (1) 55-1234-5678')).toBe('5215512345678');
  });

  it('builds the WhatsApp chat address from the digits only', () => {
    expect(whatsAppLink('+52 1 55 1234 5678')).toBe('https://wa.me/5215512345678');
  });

  it.each([
    ['525512345678', '+52 55 1234 5678'],
    ['5215512345678', '+52 55 1234 5678'],
    ['14155550123', '+14155550123'],
  ])('formats %s as %s', (digits, expected) => {
    expect(formatWhatsApp(digits)).toBe(expected);
  });
});
