import { Injectable } from '@angular/core';
import { CategoryPage, MasterCategoryService } from './master-category.service';

export const ASSET_CLASS_API = '/api/v1/md/asset-classes';

@Injectable({ providedIn: 'root' })
export class AssetClassService extends MasterCategoryService {
  constructor() { super(ASSET_CLASS_API, 'MD.ASSET_CLASS'); }
}

export const ASSET_CLASS_PAGE: CategoryPage = {
  urlQuery: true,
  allowDelete: false,
  api: AssetClassService,
  permission: 'MD.ASSET_CLASS',
  i18n: 'md.assetClass',
};
