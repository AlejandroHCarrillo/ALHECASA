import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, FormGroup } from '@angular/forms';
import { environment } from '../../../../environments/environment';
import { Advertisement } from '../advertisement.models';
import { AdvertisementFormModal, dateRangeValidator } from './advertisement-form-modal';

const URL = `${environment.apiUrl}/advertisements`;

const advertisement = (overrides: Partial<Advertisement> = {}): Advertisement => ({
  id: 'ad-1',
  title: 'Crédito hipotecario',
  text: 'Tasa preferente',
  buttonLabel: 'Cotizar',
  targetUrl: 'https://banco.test/credito',
  placements: ['Landing', 'Zones'],
  sortOrder: 3,
  startsOn: '2027-01-01',
  endsOn: '2027-01-31',
  isActive: true,
  status: 'Scheduled',
  hasImage: false,
  viewCount: 0,
  clickCount: 0,
  createdAt: '2026-11-26T10:00:00Z',
  updatedAt: null,
  ...overrides,
});

describe('dateRangeValidator', () => {
  const check = (startsOn: string, endsOn: string) =>
    dateRangeValidator(new FormGroup({ startsOn: new FormControl(startsOn), endsOn: new FormControl(endsOn) }));

  it.each([
    ['', ''],
    ['2027-01-01', ''],
    ['', '2027-01-31'],
    ['2027-01-31', '2027-01-31'],
    ['2027-01-01', '2027-01-31'],
  ])('accepts %s – %s', (start, end) => {
    expect(check(start, end)).toBeNull();
  });

  it('rejects an end before the start', () => {
    expect(check('2027-02-01', '2027-01-31')).toEqual({ dateRange: true });
  });
});

describe('AdvertisementFormModal', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AdvertisementFormModal>;
  let saved: string[];
  let cancelled: number;

  const open = (current: Advertisement | null = null): void => {
    HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdvertisementFormModal);
    fixture.componentRef.setInput('advertisement', current);
    saved = [];
    cancelled = 0;
    fixture.componentInstance.saved.subscribe((message) => saved.push(message));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.detectChanges();
  };

  const field = (id: string) => fixture.nativeElement.querySelector(`#ad-${id}`) as HTMLInputElement;
  const type = (id: string, value: string): void => {
    field(id).value = value;
    field(id).dispatchEvent(new Event('input'));
  };
  const el = (testId: string) => fixture.nativeElement.querySelector(`[data-testid="${testId}"]`) as HTMLElement;
  const click = (testId: string): void => {
    el(testId).click();
    fixture.detectChanges();
  };
  const submit = (): void => click('save');
  const text = () => fixture.nativeElement.textContent as string;
  const place = (placement: string, checked = true): void => {
    const box = el(`placement-${placement}`) as HTMLInputElement;
    box.checked = checked;
    box.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  };
  const pickImage = (file: File): void => {
    const input = el('image-input') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  };
  const png = (name = 'banner.png', size = 100) => new File([new Uint8Array(size)], name, { type: 'image/png' });
  const fill = (): void => {
    type('title', 'Oferta de verano');
    type('text', 'Hasta 20 % menos');
    type('button', 'Ver oferta');
    type('url', 'https://tienda.test/oferta');
    place('Landing');
    fixture.detectChanges();
  };

  afterEach(() => http.verify());

  it('opens empty with a default button text and nothing chosen', () => {
    open();

    expect(field('title').value).toBe('');
    expect(field('button').value).toBe('Conocer más');
    expect(field('order').value).toBe('0');
    expect(text()).toContain('Agregar anuncio');
    expect((el('placement-Landing') as HTMLInputElement).checked).toBe(false);
  });

  it('opens with the current data when editing', () => {
    open(advertisement());

    expect(text()).toContain('Editar anuncio');
    expect(field('title').value).toBe('Crédito hipotecario');
    expect(field('text').value).toBe('Tasa preferente');
    expect(field('button').value).toBe('Cotizar');
    expect(field('url').value).toBe('https://banco.test/credito');
    expect(field('order').value).toBe('3');
    expect(field('start').value).toBe('2027-01-01');
    expect(field('end').value).toBe('2027-01-31');
    expect((el('placement-Landing') as HTMLInputElement).checked).toBe(true);
    expect((el('placement-Zones') as HTMLInputElement).checked).toBe(true);
    expect((el('placement-Workspace') as HTMLInputElement).checked).toBe(false);
  });

  it('requires a title, a button text, a link and a page, and sends nothing', () => {
    open();
    type('button', '  ');

    submit();

    expect(text()).toContain('El título es obligatorio.');
    expect(text()).toContain('El texto del botón es obligatorio.');
    expect(text()).toContain('Captura una dirección que empiece con http:// o https://.');
    expect(el('placements-error')).not.toBeNull();
    http.expectNone(URL);
  });

  it.each(['javascript:alert(1)', 'tienda.test', 'ftp://tienda.test'])('rejects the link "%s"', (url) => {
    open();
    fill();
    type('url', url);

    submit();

    expect(text()).toContain('Captura una dirección que empiece con http:// o https://.');
    http.expectNone(URL);
  });

  it('rejects an order that is not a whole number from 0 to 9999', () => {
    open();
    fill();

    for (const value of ['-1', '1.5', '10000', '']) {
      type('order', value);
      submit();
      expect(text()).toContain('Captura un número entero de 0 a 9999.');
    }
    http.expectNone(URL);
  });

  it('rejects an end date before the start date', () => {
    open();
    fill();
    type('start', '2027-02-01');
    type('end', '2027-01-31');
    fixture.detectChanges();

    expect(el('date-range-error')).not.toBeNull();
    submit();
    http.expectNone(URL);
  });

  it('creates the advertisement trimmed, with the chosen pages in a fixed order, and reports it', () => {
    open();
    type('title', '  Oferta de verano ');
    type('text', '   ');
    type('button', ' Ver oferta ');
    type('url', ' https://tienda.test/oferta ');
    type('order', '5');
    place('Workspace');
    place('Landing');
    place('PropertyDetail');
    place('PropertyDetail', false);

    submit();

    const req = http.expectOne(URL);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      title: 'Oferta de verano',
      text: null,
      buttonLabel: 'Ver oferta',
      targetUrl: 'https://tienda.test/oferta',
      placements: ['Landing', 'Workspace'],
      sortOrder: 5,
      startsOn: null,
      endsOn: null,
      isActive: true,
    });
    req.flush(advertisement());
    expect(saved).toEqual(['Anuncio creado correctamente.']);
  });

  it('uploads the chosen image after saving the data', () => {
    open();
    fill();
    const file = png();
    pickImage(file);

    submit();
    http.expectOne(URL).flush(advertisement());

    const upload = http.expectOne(`${URL}/ad-1/image`);
    expect(upload.request.method).toBe('PUT');
    expect((upload.request.body as FormData).get('file')).toBeInstanceOf(File);
    upload.flush(advertisement({ hasImage: true }));
    expect(saved).toEqual(['Anuncio creado correctamente.']);
  });

  it('updates an existing advertisement and keeps its image when nothing changes', () => {
    open(advertisement({ hasImage: true }));
    type('title', 'Nuevo título');

    submit();

    const req = http.expectOne(`${URL}/ad-1`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toMatchObject({
      title: 'Nuevo título',
      placements: ['Landing', 'Zones'],
      startsOn: '2027-01-01',
      endsOn: '2027-01-31',
    });
    req.flush(advertisement({ title: 'Nuevo título', hasImage: true }));
    http.expectNone(`${URL}/ad-1/image`);
    expect(saved).toEqual(['Anuncio actualizado correctamente.']);
  });

  it('removes the saved image when asked', () => {
    open(advertisement({ hasImage: true }));
    expect(el('image-preview').querySelector('img')).not.toBeNull();

    click('image-remove');
    expect(el('image-preview').querySelector('img')).toBeNull();
    submit();

    http.expectOne(`${URL}/ad-1`).flush(advertisement({ hasImage: true }));
    const removal = http.expectOne(`${URL}/ad-1/image`);
    expect(removal.request.method).toBe('DELETE');
    removal.flush(advertisement({ hasImage: false }));
    expect(saved).toEqual(['Anuncio actualizado correctamente.']);
  });

  it('rejects a file that is not an image or is too big, and keeps the current one', () => {
    open(advertisement({ hasImage: true }));

    pickImage(new File(['hola'], 'nota.txt', { type: 'text/plain' }));
    expect(el('image-problem').textContent).toContain('no es una imagen JPG, PNG o WebP');

    pickImage(png('enorme.png', 5 * 1024 * 1024 + 1));
    expect(el('image-problem').textContent).toContain('pesa más de 5 MB');
    expect(el('image-preview').querySelector('img')).not.toBeNull();
  });

  it('shows the server error and keeps the form open when saving fails', () => {
    open();
    fill();

    submit();
    http.expectOne(URL).flush({ errors: { Title: ['Título inválido.'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(text()).toContain('Revisa los datos capturados: Título inválido.');
    expect(saved).toEqual([]);
  });

  it('when only the image fails, says so and a retry updates the same advertisement instead of creating another', () => {
    open();
    fill();
    pickImage(png());

    submit();
    http.expectOne(URL).flush(advertisement());
    http.expectOne(`${URL}/ad-1/image`).flush({ errors: { File: ['Imagen inválida.'] } }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(text()).toContain('El anuncio se guardó, pero la imagen no');
    expect(text()).toContain('Imagen inválida.');
    expect(saved).toEqual([]);

    submit();
    const retry = http.expectOne(`${URL}/ad-1`);
    expect(retry.request.method).toBe('PUT');
    retry.flush(advertisement());
    http.expectOne(`${URL}/ad-1/image`).flush(advertisement({ hasImage: true }));
    expect(saved).toEqual(['Anuncio actualizado correctamente.']);
  });

  it('cancels without sending anything', () => {
    open();
    fill();

    click('cancel');

    expect(cancelled).toBe(1);
    http.expectNone(URL);
  });
});
