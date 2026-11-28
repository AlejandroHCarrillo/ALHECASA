import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { PagedResult } from '../../../shared/models/paged-result';
import { ToastService } from '../../../shared/services/toast.service';
import { Advertisement } from '../advertisement.models';
import { AdvertisementList } from './advertisement-list';

const URL = `${environment.apiUrl}/advertisements`;

const advertisement = (id: string, overrides: Partial<Advertisement> = {}): Advertisement => ({
  id,
  title: `Anuncio ${id}`,
  text: null,
  buttonLabel: 'Conocer más',
  targetUrl: `https://${id}.test`,
  placements: ['Landing', 'PropertyDetail'],
  sortOrder: 0,
  startsOn: null,
  endsOn: null,
  isActive: true,
  status: 'Active',
  hasImage: false,
  viewCount: 1200,
  clickCount: 30,
  createdAt: '2026-11-26T10:00:00Z',
  updatedAt: null,
  ...overrides,
});

const paged = (items: Advertisement[], page = 1, totalCount = items.length): PagedResult<Advertisement> => ({
  items,
  page,
  pageSize: 10,
  totalCount,
  totalPages: Math.ceil(totalCount / 10),
});

describe('AdvertisementList', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AdvertisementList>;

  const getList = (search = '', page = 1) =>
    http.expectOne(
      (r) =>
        r.method === 'GET' &&
        r.url === URL &&
        r.params.get('page') === String(page) &&
        r.params.get('pageSize') === '10' &&
        (r.params.get('search') ?? '') === search,
    );

  const open = (items: Advertisement[] = [advertisement('a'), advertisement('b')], totalCount = items.length): void => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdvertisementList);
    fixture.detectChanges();
    getList().flush(paged(items, 1, totalCount));
    fixture.detectChanges();
  };

  const rows = () => Array.from(fixture.nativeElement.querySelectorAll('[data-testid="ad-row"]') as NodeListOf<HTMLElement>);
  const button = (row: HTMLElement, label: string) => row.querySelector(`button[aria-label="${label}"]`) as HTMLButtonElement;
  const text = () => fixture.nativeElement.textContent as string;
  const toasts = () => TestBed.inject(ToastService).toasts().map((t) => t.message);

  beforeEach(() => {
    // jsdom no implementa <dialog>.showModal().
    HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('shows each advertisement with its pages, validity, status and figures', () => {
    open([
      advertisement('a'),
      advertisement('b', {
        status: 'Scheduled',
        startsOn: '2027-01-01',
        endsOn: '2027-01-31',
        placements: ['Zones'],
        isActive: true,
        sortOrder: 4,
      }),
      advertisement('c', { status: 'Inactive', isActive: false, endsOn: '2027-03-01' }),
    ]);

    const [first, second, third] = rows().map((r) => r.textContent as string);
    expect(first).toContain('Anuncio a');
    expect(first).toContain('Portada');
    expect(first).toContain('Detalle');
    expect(first).toContain('Siempre');
    expect(first).toContain('Activo');
    expect(first).toContain('1,200');
    expect(first).toContain('30');

    expect(second).toContain('Zonas');
    expect(second).toContain('01/01/2027');
    expect(second).toContain('31/01/2027');
    expect(second).toContain('Programado');

    expect(third).toContain('Sin inicio');
    expect(third).toContain('01/03/2027');
    expect(third).toContain('Desactivado');
  });

  it('shows a thumbnail only for the advertisements that have an image', () => {
    open([advertisement('a', { hasImage: true }), advertisement('b')]);

    const [withImage, without] = rows();
    expect(withImage.querySelector('img')?.getAttribute('src')).toContain('/public/ads/a/image');
    expect(without.querySelector('img')).toBeNull();
  });

  it('says so when there are none', () => {
    open([]);

    expect(text()).toContain('No se encontraron anuncios.');
  });

  it('shows the server error when loading fails', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdvertisementList);
    fixture.detectChanges();

    getList().flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(text()).toContain('El servidor no pudo completar la operación');
  });

  it('searches after a pause in typing, starting again from the first page', () => {
    vi.useFakeTimers();
    open();
    const search = fixture.nativeElement.querySelector('input[type="search"]') as HTMLInputElement;

    search.value = 'hipoteca';
    search.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(299);
    http.expectNone((r) => r.method === 'GET' && r.params.get('search') === 'hipoteca');

    vi.advanceTimersByTime(1);
    getList('hipoteca').flush(paged([advertisement('h')]));
    fixture.detectChanges();

    expect(rows()).toHaveLength(1);
    expect(rows()[0].textContent).toContain('Anuncio h');
  });

  it('goes to another page', () => {
    open([advertisement('a')], 25);

    (fixture.nativeElement.querySelector('button[aria-label="Página siguiente"]') as HTMLButtonElement).click();
    getList('', 2).flush(paged([advertisement('z')], 2, 25));
    fixture.detectChanges();

    expect(rows()[0].textContent).toContain('Anuncio z');
  });

  it('opens a read-only detail with the figures when a row is pressed', () => {
    open();

    rows()[0].click();
    fixture.detectChanges();

    const detail = fixture.nativeElement.querySelector('app-advertisement-detail-modal') as HTMLElement;
    expect(detail).not.toBeNull();
    expect(detail.textContent).toContain('Anuncio a');
    expect(detail.querySelector('[data-testid="views"]')?.textContent).toContain('1,200');
    expect(detail.querySelector('[data-testid="clicks"]')?.textContent).toContain('2.5 % de las vistas');
  });

  it('opens the empty form to add', () => {
    open();

    (fixture.nativeElement.querySelector('button.btn-primary') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(text()).toContain('Agregar anuncio');
  });

  it('opens the form prefilled to edit, without opening the detail', () => {
    open();

    button(rows()[1], 'Editar anuncio').click();
    fixture.detectChanges();

    expect(text()).toContain('Editar anuncio');
    expect((fixture.nativeElement.querySelector('#ad-title') as HTMLInputElement).value).toBe('Anuncio b');
    expect(fixture.nativeElement.querySelector('app-advertisement-detail-modal')).toBeNull();
  });

  it('reloads the list after the form is closed, because a partial save may have changed it', () => {
    open();
    button(rows()[0], 'Editar anuncio').click();
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('[data-testid="cancel"]') as HTMLButtonElement).click();
    getList().flush(paged([advertisement('a')]));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('app-advertisement-form-modal')).toBeNull();
    expect(rows()).toHaveLength(1);
  });

  it('turns an advertisement off without opening the form, keeping everything else as it was', () => {
    open([advertisement('a', { text: 'Hola', startsOn: '2027-01-01', endsOn: '2027-01-31', sortOrder: 2 })]);

    button(rows()[0], 'Desactivar anuncio').click();

    const req = http.expectOne(`${URL}/a`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({
      title: 'Anuncio a',
      text: 'Hola',
      buttonLabel: 'Conocer más',
      targetUrl: 'https://a.test',
      placements: ['Landing', 'PropertyDetail'],
      sortOrder: 2,
      startsOn: '2027-01-01',
      endsOn: '2027-01-31',
      isActive: false,
    });
    req.flush(advertisement('a', { isActive: false, status: 'Inactive' }));
    getList().flush(paged([advertisement('a', { isActive: false, status: 'Inactive' })]));
    fixture.detectChanges();

    expect(toasts()).toContain('Anuncio desactivado.');
    expect(rows()[0].textContent).toContain('Desactivado');
    expect(button(rows()[0], 'Activar anuncio')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('app-advertisement-detail-modal')).toBeNull();
  });

  it('turns an advertisement on and shows the error when that fails', () => {
    open([advertisement('a', { isActive: false, status: 'Inactive' })]);

    button(rows()[0], 'Activar anuncio').click();
    const req = http.expectOne(`${URL}/a`);
    expect((req.request.body as { isActive: boolean }).isActive).toBe(true);
    req.flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(text()).toContain('El servidor no pudo completar la operación');
    expect(toasts()).toEqual([]);
  });

  it('asks before deleting and deletes after confirming', () => {
    open();

    button(rows()[0], 'Eliminar anuncio').click();
    fixture.detectChanges();
    expect(text()).toContain('¿Seguro que deseas eliminar el anuncio');
    http.expectNone(`${URL}/a`);

    (fixture.nativeElement.querySelector('[data-testid="confirm-delete"]') as HTMLButtonElement).click();
    const req = http.expectOne(`${URL}/a`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
    getList().flush(paged([advertisement('b')]));
    fixture.detectChanges();

    expect(toasts()).toContain('Anuncio eliminado correctamente.');
    expect(rows()).toHaveLength(1);
  });

  it('keeps the confirmation open and shows the error when deleting fails', () => {
    open();
    button(rows()[0], 'Eliminar anuncio').click();
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('[data-testid="confirm-delete"]') as HTMLButtonElement).click();
    http.expectOne(`${URL}/a`).flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(text()).toContain('El servidor no pudo completar la operación');
    expect(text()).toContain('¿Seguro que deseas eliminar el anuncio');
  });

  it('goes back a page when the last advertisement of the page is deleted', () => {
    open([advertisement('a')], 11);
    (fixture.nativeElement.querySelector('button[aria-label="Página siguiente"]') as HTMLButtonElement).click();
    getList('', 2).flush(paged([advertisement('z')], 2, 11));
    fixture.detectChanges();

    button(rows()[0], 'Eliminar anuncio').click();
    fixture.detectChanges();
    (fixture.nativeElement.querySelector('[data-testid="confirm-delete"]') as HTMLButtonElement).click();
    http.expectOne(`${URL}/z`).flush(null, { status: 204, statusText: 'No Content' });

    getList('', 1).flush(paged([advertisement('a')], 1, 10));
  });
});
