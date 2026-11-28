/** Longitudes de la configuración del sitio; son las mismas que valida la API. */
export const SITE_SETTINGS_LIMITS = {
  companyName: 150,
  email: 254,
  supportHours: 150,
  address: 250,
  socialUrl: 300,
  whatsAppMinDigits: 10,
  whatsAppMaxDigits: 15,
} as const;

/** La configuración tal como la edita el administrador de plataforma. */
export interface SiteSettings {
  companyName: string;
  contactEmail: string | null;
  privacyEmail: string | null;
  whatsAppNumber: string | null;
  supportHours: string | null;
  address: string | null;
  facebookUrl: string | null;
  instagramUrl: string | null;
  xUrl: string | null;
  youTubeUrl: string | null;
  updatedAt: string | null;
}

export type SaveSiteSettingsRequest = Omit<SiteSettings, 'updatedAt'>;

/** Lo que ve un visitante para armar el pie de página. El correo de privacidad ya viene resuelto. */
export type PublicSiteSettings = Omit<SiteSettings, 'updatedAt'>;

/** Valores mientras no se han cargado (o si la carga falla): el pie de página solo muestra el nombre de la plataforma. */
export const DEFAULT_PUBLIC_SETTINGS: PublicSiteSettings = {
  companyName: 'ALHECASA',
  contactEmail: null,
  privacyEmail: null,
  whatsAppNumber: null,
  supportHours: null,
  address: null,
  facebookUrl: null,
  instagramUrl: null,
  xUrl: null,
  youTubeUrl: null,
};

/** Cuántos dígitos tiene un número, sin contar +, espacios, guiones ni paréntesis. */
export function digitsOf(value: string): string {
  return value.replace(/\D/g, '');
}

/** Dirección para abrir un chat de WhatsApp con ese número (solo dígitos, con la clave del país). */
export function whatsAppLink(number: string): string {
  return `https://wa.me/${digitsOf(number)}`;
}

/** El número en un formato legible: «+52 55 1234 5678». Si no se reconoce el largo, se devuelve con «+» al inicio. */
export function formatWhatsApp(number: string): string {
  const digits = digitsOf(number);
  if (digits.length === 12 && digits.startsWith('52')) {
    return `+52 ${digits.slice(2, 4)} ${digits.slice(4, 8)} ${digits.slice(8)}`;
  }

  // Los números móviles de México llevan un 1 después de la clave del país: 52 1 55 1234 5678.
  if (digits.length === 13 && digits.startsWith('521')) {
    return `+52 ${digits.slice(3, 5)} ${digits.slice(5, 9)} ${digits.slice(9)}`;
  }

  return `+${digits}`;
}
