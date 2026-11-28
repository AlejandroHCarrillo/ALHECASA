import { environment } from '../../../environments/environment';

/** Las páginas donde puede mostrarse la barra lateral de publicidad (los mismos nombres que la API). */
export type AdPlacement = 'Landing' | 'Zones' | 'PropertyDetail' | 'AgencyPage' | 'Workspace';

export const AD_PLACEMENTS: readonly AdPlacement[] = ['Landing', 'Zones', 'PropertyDetail', 'AgencyPage', 'Workspace'];

export const AD_PLACEMENT_LABELS: Record<AdPlacement, string> = {
  Landing: 'Portada',
  Zones: 'Páginas por zona',
  PropertyDetail: 'Detalle de una publicación',
  AgencyPage: 'Publicaciones de una inmobiliaria',
  Workspace: 'Área de trabajo (con sesión)',
};

/** Nombres cortos para las columnas de una tabla. */
export const AD_PLACEMENT_SHORT_LABELS: Record<AdPlacement, string> = {
  Landing: 'Portada',
  Zones: 'Zonas',
  PropertyDetail: 'Detalle',
  AgencyPage: 'Inmobiliaria',
  Workspace: 'Trabajo',
};

/** Situación de un anuncio hoy: si está activo y dentro de su vigencia. */
export type AdStatus = 'Inactive' | 'Scheduled' | 'Active' | 'Expired';

export const AD_STATUS_LABELS: Record<AdStatus, string> = {
  Inactive: 'Desactivado',
  Scheduled: 'Programado',
  Active: 'Activo',
  Expired: 'Vencido',
};

export const AD_STATUS_BADGES: Record<AdStatus, string> = {
  Inactive: 'badge-ghost',
  Scheduled: 'badge-info',
  Active: 'badge-success',
  Expired: 'badge-warning',
};

/** Un anuncio tal como lo ve el administrador de plataforma. Las fechas son «aaaa-mm-dd» (días, no horas). */
export interface Advertisement {
  id: string;
  title: string;
  text: string | null;
  buttonLabel: string;
  targetUrl: string;
  placements: AdPlacement[];
  sortOrder: number;
  startsOn: string | null;
  endsOn: string | null;
  isActive: boolean;
  status: AdStatus;
  hasImage: boolean;
  viewCount: number;
  clickCount: number;
  createdAt: string;
  updatedAt: string | null;
}

/** Lo que el administrador captura de un anuncio. La imagen se sube aparte. */
export interface SaveAdvertisementRequest {
  title: string;
  text: string | null;
  buttonLabel: string;
  targetUrl: string;
  placements: AdPlacement[];
  sortOrder: number;
  startsOn: string | null;
  endsOn: string | null;
  isActive: boolean;
}

/** Lo que ve un visitante: sin cifras, fechas ni páginas. */
export interface PublicAdvertisement {
  id: string;
  title: string;
  text: string | null;
  buttonLabel: string;
  targetUrl: string;
  hasImage: boolean;
}

/** Mismos límites que la API (`AdvertisementLimits`). */
export const ADVERTISEMENT_LIMITS = {
  title: 100,
  text: 300,
  buttonLabel: 40,
  targetUrl: 500,
  maxSortOrder: 9999,
} as const;

/** Formatos y tamaño aceptados para la imagen (igual que las fotos de las propiedades). */
export const AD_IMAGE_LIMITS = {
  maxBytes: 5 * 1024 * 1024,
  acceptedTypes: ['image/jpeg', 'image/png', 'image/webp'],
} as const;

/**
 * Dirección de la imagen de un anuncio (la API la entrega sin sesión). La imagen puede cambiar en la misma dirección, así que
 * `version` obliga al navegador a pedirla de nuevo.
 */
export function adImageUrl(id: string, version?: number): string {
  const url = `${environment.apiUrl}/public/ads/${id}/image`;
  return version === undefined ? url : `${url}?v=${version}`;
}
