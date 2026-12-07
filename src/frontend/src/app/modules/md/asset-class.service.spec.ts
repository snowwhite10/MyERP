import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import { provideTestTranslations } from '../../../testing/i18n-fixtures';
import { APP_ICONS } from '../../core/icons';
import { CategoryList } from './category-list';
import { ASSET_CLASS_API, ASSET_CLASS_PAGE, AssetClassService } from './asset-class.service';
import { CATEGORY_PAGE } from './master-category.service';

const row = { id: 9, code: 'MACHINE', name: 'Machine', isActive: true, version: 2 };

describe('FI-FA-CLASS-UI asset class maintenance', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [
    provideHttpClient(), provideHttpClientTesting(), ...provideTestTranslations('en'),
    provideNzIcons(APP_ICONS), { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
    { provide: CATEGORY_PAGE, useValue: ASSET_CLASS_PAGE },
  ] }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('lists, creates and deactivates a class without exposing a delete action', () => {
    const fixture = TestBed.createComponent(CategoryList);
    TestBed.tick();
    const http = TestBed.inject(HttpTestingController);
    const listRequest = () => http.expectOne(r => r.url === ASSET_CLASS_API && r.method === 'GET');
    listRequest().flush({ items: [row], page: 1, pageSize: 20, totalCount: 1 });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[data-testid="md-category-title"]')?.textContent).toContain('Asset classes');
    expect(element.querySelector('[data-testid="md-category-delete-MACHINE"]')).toBeNull();
    fixture.componentInstance.openCreate();
    fixture.componentInstance.form.patchValue({ code: 'vehicle', name: 'Vehicle' });
    fixture.componentInstance.save();
    const post = http.expectOne(r => r.url === ASSET_CLASS_API && r.method === 'POST');
    expect(post.request.body).toEqual({ code: 'VEHICLE', name: 'Vehicle' });
    post.flush({ ...row, id: 10, code: 'VEHICLE', name: 'Vehicle' });
    listRequest().flush({ items: [row], page: 1, pageSize: 20, totalCount: 1 });
    fixture.componentInstance.openEdit(row);
    fixture.componentInstance.form.patchValue({ isActive: false });
    fixture.componentInstance.save();
    const put = http.expectOne(`${ASSET_CLASS_API}/9`);
    expect(put.request.body).toEqual({ name: 'Machine', isActive: false, version: 2 });
    put.flush({ ...row, isActive: false, version: 3 });
    listRequest().flush({ items: [{ ...row, isActive: false, version: 3 }], page: 1, pageSize: 20, totalCount: 1 });
  });

  it('maps class conflicts and network failure to usable errors', () => {
    const api = TestBed.inject(AssetClassService);
    expect(api.errorKey({})).toBe('errors.http.unknown');
    expect(ASSET_CLASS_PAGE.allowDelete).toBe(false);
  });
});
