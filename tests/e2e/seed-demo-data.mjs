// English demo data for documentation screenshots (WU-DOC-P1-DEMO-DATA, ADR-290). Not an E2E test.
// Runs against the isolated demo database only (Capture-RealUiShots.ps1 points the API at myerp_demo and seeds
// it with Seed:Language=en first). Every record goes through the public API, so normal validation, numbering,
// approval and audit rules apply. Idempotent: master data is matched by code and created only when missing.
// Usage: node seed-demo-data.mjs   (env MYERP_DOC_SHOT_API, MYERP_DOC_SHOT_USER, MYERP_DOC_SHOT_PASSWORD)
const api = process.env.MYERP_DOC_SHOT_API ?? process.env.E2E_API_URL;
const username = process.env.MYERP_DOC_SHOT_USER;
const password = process.env.MYERP_DOC_SHOT_PASSWORD;
if (!api || !username || !password) throw new Error('Demo API URL and seed credentials are required.');
const root = `${api}/api/v1`;
const COMPANY = 'TW01';

let headers = { 'Content-Type': 'application/json' };

async function call(method, path, body, accept = [200, 201, 204]) {
  const response = await fetch(`${root}${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const text = await response.text();
  if (!accept.includes(response.status)) throw new Error(`${method} ${path} -> ${response.status}: ${text.slice(0, 600)}`);
  return text ? JSON.parse(text) : null;
}
const get = path => call('GET', path);
const post = (path, body) => call('POST', path, body);
const rowsOf = value => Array.isArray(value) ? value : value?.items ?? [];

async function login() {
  const captcha = await call('GET', '/sys/auth/captcha');
  const tokens = await post('/sys/auth/login', { username, password, captchaId: captcha.captchaId, captchaCode: '123456' });
  headers = { ...headers, Authorization: `Bearer ${tokens.accessToken}` };
  const { companies } = await get('/sys/auth/authorization');
  const company = companies.find(c => c.code === COMPANY);
  if (!company) throw new Error(`Company ${COMPANY} is missing: run the seeder first.`);
  if (!/^[\x20-\x7E]+$/.test(company.name)) {
    throw new Error(`Company ${COMPANY} is named "${company.name}": the demo database must be seeded with Seed:Language=en.`);
  }
  headers = { ...headers, 'X-Company-Id': String(company.id) };
}

const counts = {};
/** Returns the record with this code, creating it first when missing. */
async function ensure(path, code, body, listPath = `${path}?pageSize=200`) {
  const found = rowsOf(await get(listPath)).find(x => x.code === code);
  if (found) return found;
  const created = await post(path, { code, ...body });
  counts[path] = (counts[path] ?? 0) + 1;
  return created;
}
async function ensureAll(path, rows, toBody) {
  const result = {};
  for (const row of rows) result[row[0]] = await ensure(path, row[0], toBody(row));
  return result;
}

await login();

// Chart of accounts: the seeder creates the base tree in English; add the accounts the demo categories post to.
const accounts = Object.fromEntries(rowsOf(await get('/md/accounts')).map(a => [a.code, a]));
for (const [code, name, parent] of [
  ['4201', 'Other Income', '4'], ['4202', 'Interest Income', '4'],
  ['6201', 'Freight Expense', '6'], ['6202', 'Utilities Expense', '6'], ['6203', 'Office Expense', '6'], ['6204', 'Bank Charges', '6'],
]) {
  if (!accounts[code]) {
    accounts[code] = await post('/md/accounts', { code, name, parentId: accounts[parent].id, accountType: null, balanceDirection: null });
    counts['/md/accounts'] = (counts['/md/accounts'] ?? 0) + 1;
  }
}

const currencies = Object.fromEntries(rowsOf(await get('/md/currencies?pageSize=200')).map(c => [c.code, c]));
for (const [code, rate] of [['USD', 32.15], ['HKD', 4.12], ['CNY', 4.45], ['JPY', 0.2125]]) {
  const currency = currencies[code];
  if (!currency || currency.isBase) continue;
  const rates = rowsOf(await get(`/md/currencies/${currency.id}/rates?pageSize=200`));
  if (rates.length) continue;
  await post(`/md/currencies/${currency.id}/rates`, { effectiveFrom: '2026-01-01', effectiveTo: null, rate });
  counts.rates = (counts.rates ?? 0) + 1;
}

const uoms = await ensureAll('/md/uoms', [
  ['PCS', 'Piece', 0], ['BOX', 'Box', 0], ['SET', 'Set', 0], ['PACK', 'Pack', 0], ['KG', 'Kilogram', 3], ['M', 'Metre', 2], ['HR', 'Hour', 2],
], ([, name, decimalPlaces]) => ({ name, decimalPlaces }));

const customerCategories = await ensureAll('/md/customer-categories', [
  ['RET', 'Retail Chains'], ['WHL', 'Wholesale Distributors'], ['CON', 'Construction Contractors'], ['ONL', 'Online Stores'],
  ['FAC', 'Facility Management'],
], ([, name]) => ({ name }));
const supplierCategories = await ensureAll('/md/supplier-categories', [
  ['RAW', 'Raw Materials'], ['FST', 'Fastener Makers'], ['TLS', 'Tool Manufacturers'], ['PKG', 'Packaging'], ['SVC', 'Logistics Services'],
], ([, name]) => ({ name }));
const brands = await ensureAll('/md/item-brands', [
  ['ACME', 'Acme Pro'], ['NORD', 'Nordic Steel'], ['TITAN', 'Titan Tools'], ['VOLT', 'VoltLine'], ['EVER', 'EverPack'],
], ([, name]) => ({ name }));

const itemCategories = {};
for (const [code, name, parent] of [
  ['HW', 'Hardware', null], ['FST', 'Fasteners', 'HW'], ['TLS', 'Hand and Power Tools', 'HW'], ['ELE', 'Electrical', null],
  ['PKG', 'Packaging Materials', null], ['KIT', 'Kits and Sets', 'HW'],
]) {
  itemCategories[code] = await ensure('/md/item-categories', code, { name, parentId: parent ? itemCategories[parent].id : null });
}

const taxCodes = {};
for (const [code, name, taxType, ratePercent] of [
  ['VAT5', 'Output VAT 5%', 'Output', 5], ['INVAT5', 'Input VAT 5%', 'Input', 5], ['ZERO', 'Zero-rated Export', 'Output', 0],
  ['EXEMPT', 'Tax Exempt Purchase', 'Input', 0], ['GEN5', 'General VAT 5%', 'Both', 5],
]) {
  const tax = await ensure('/md/tax-codes', code, { name, taxType });
  const rates = rowsOf(await get(`/md/tax-codes/${tax.id}/rates?pageSize=200`));
  if (!rates.length) await post(`/md/tax-codes/${tax.id}/rates`, { effectiveFrom: '2020-01-01', effectiveTo: null, ratePercent });
  taxCodes[code] = tax;
}

const paymentTerms = await ensureAll('/md/payment-terms', [
  ['COD', 'Cash on Delivery', 0], ['N15', 'Net 15 Days', 15], ['N30', 'Net 30 Days', 30], ['N45', 'Net 45 Days', 45], ['N60', 'Net 60 Days', 60],
], ([, name, days]) => ({ name, dueType: 'NetDays', days, closingDay: null, months: null, paymentDay: null }));
const settlementMethods = await ensureAll('/md/settlement-methods', [
  ['CASH', 'Cash'], ['TT', 'Telegraphic Transfer'], ['CHQ', 'Cheque'], ['CARD', 'Credit Card'], ['DD', 'Direct Debit'],
], ([, name]) => ({ name }));

const warehouses = await ensureAll('/md/warehouses', [
  ['MAIN', 'Main Warehouse', '88 Harbor Road, Taipei', 'Daniel Lee', '+886 2 2700 1001'],
  ['CDC', 'Central Distribution Centre', '12 Industrial Park Avenue, Taichung', 'Grace Lin', '+886 4 2350 2002'],
  ['SDC', 'Southern Distribution Centre', '5 Port Street, Kaohsiung', 'Kevin Wu', '+886 7 3310 3003'],
  ['SPR', 'Spare Parts Store', '88 Harbor Road, Taipei', 'Amy Chen', '+886 2 2700 1004'],
  ['RTN', 'Returns Holding Area', '88 Harbor Road, Taipei', 'Brian Huang', '+886 2 2700 1005'],
], ([, name, address, contactName, phone]) => ({ name, address, contactName, phone }));

const fundAccounts = await ensureAll('/md/fund-accounts', [
  ['CASH01', 'Petty Cash - Head Office', 'TWD', 'Cash', null, null, '1101'],
  ['BANK01', 'Operating Account', 'TWD', 'Bank', 'Harbour Commercial Bank', '012-345-678901', '1102'],
  ['BANK02', 'Payroll Account', 'TWD', 'Bank', 'Harbour Commercial Bank', '012-345-678902', '1102'],
  ['BANK03', 'USD Collection Account', 'USD', 'Bank', 'Pacific Trust Bank', '889-120-004455', '1102'],
  ['CASH02', 'Petty Cash - Kaohsiung', 'TWD', 'Cash', null, null, '1101'],
], ([, name, currency, fundType, bankName, bankAccountNo, ledger]) => ({ name, currencyId: currencies[currency].id, fundType,
  bankName, bankAccountNo, ledgerAccountId: accounts[ledger].id }));

const incomeExpense = await ensureAll('/md/income-expense-categories', [
  ['OTHINC', 'Miscellaneous Income', 'Income', '4201'], ['INTINC', 'Bank Interest Income', 'Income', '4202'],
  ['SCRAP', 'Scrap Sales', 'Income', '4201'], ['FRT', 'Freight Charges', 'Expense', '6201'], ['UTIL', 'Utilities', 'Expense', '6202'],
  ['OFFICE', 'Office Supplies', 'Expense', '6203'], ['BANKFEE', 'Bank Charges', 'Expense', '6204'], ['RENT', 'Office Rent', 'Expense', '6102'],
], ([, name, direction, ledger]) => ({ name, direction, ledgerAccountId: accounts[ledger].id }));

const processCategories = await ensureAll('/md/process-categories', [
  ['CUT', 'Cutting', 10], ['ASM', 'Assembly', 20], ['PKG', 'Packing', 30], ['QC', 'Quality Control', 40], ['FIN', 'Finishing', 50],
], ([, name, sortOrder]) => ({ name, sortOrder }));
await ensureAll('/md/processes', [
  ['CUT-01', 'Steel Rod Cutting', 'CUT', 'HR', 450, 10], ['ASM-01', 'Tool Kit Assembly', 'ASM', 'HR', 380, 20],
  ['PKG-01', 'Carton Packing', 'PKG', 'HR', 260, 30], ['QC-01', 'Final Inspection', 'QC', 'HR', 420, 40],
  ['FIN-01', 'Zinc Plating', 'FIN', 'KG', 35, 50],
], ([, name, category, uom, standardRate, sortOrder]) => ({ name, categoryId: processCategories[category].id, uomId: uoms[uom].id,
  standardRate, sortOrder }));

const items = await ensureAll('/md/items', [
  ['P1001', 'Steel Bolt M8 x 40', 'Zinc plated, grade 8.8', 'PCS', 'NORD', 'FST'],
  ['P1002', 'Hex Nut M8', 'Zinc plated, grade 8', 'PCS', 'NORD', 'FST'],
  ['P1003', 'Flat Washer M8', 'Stainless steel A2', 'PCS', 'NORD', 'FST'],
  ['P1004', 'Hex Bolt M10 x 50', 'Hot-dip galvanized', 'PCS', 'NORD', 'FST'],
  ['P1005', 'Wood Screw 4 x 30', 'Box of 200', 'BOX', 'ACME', 'FST'],
  ['P2001', 'Cordless Drill 18V', 'Two batteries and charger', 'PCS', 'TITAN', 'TLS'],
  ['P2002', 'Claw Hammer 16 oz', 'Fibreglass handle', 'PCS', 'TITAN', 'TLS'],
  ['P2003', 'Measuring Tape 5 m', 'Metric and imperial', 'PCS', 'ACME', 'TLS'],
  ['P2004', 'Steel Toolbox 19 inch', 'Lockable lid', 'PCS', 'ACME', 'TLS'],
  ['P3001', 'LED Work Light 20W', 'IP65, 1800 lm', 'PCS', 'VOLT', 'ELE'],
  ['P3002', 'Cable Tie 200 mm', 'Pack of 100, black nylon', 'PACK', 'VOLT', 'ELE'],
  ['P4001', 'Corrugated Carton 40 x 30 x 30', 'Double wall', 'PCS', 'EVER', 'PKG'],
  ['K5001', 'Starter Tool Kit', 'Hammer, tape and toolbox', 'SET', 'ACME', 'KIT'],
], ([, name, specification, uom, brand, category]) => ({ name, specification, baseUomId: uoms[uom].id, brandId: brands[brand].id,
  categoryId: itemCategories[category].id }));

async function ensurePartner(path, rows, categories) {
  const result = {};
  for (const [code, name, category, term, method] of rows) {
    let partner = await ensure(path, code, { name, categoryId: categories[category].id,
      defaultPaymentTermId: paymentTerms[term].id, defaultSettlementMethodId: settlementMethods[method].id });
    if (partner.reviewStatus !== 'Approved') {
      const submitted = await post(`${path}/${partner.id}/submit`, { version: partner.version });
      partner = submitted?.id ? submitted : partner;
    }
    result[code] = partner;
  }
  return result;
}
const customers = await ensurePartner('/md/customers', [
  ['C0001', 'Northwind Retail Ltd.', 'RET', 'N30', 'TT'], ['C0002', 'Blue Harbor Hardware', 'RET', 'N30', 'TT'],
  ['C0003', 'Summit Construction Co.', 'CON', 'N60', 'CHQ'], ['C0004', 'Greenfield Home Center', 'RET', 'N45', 'TT'],
  ['C0005', 'Pacific Industrial Supply', 'WHL', 'N30', 'TT'], ['C0006', 'Riverside Engineering', 'CON', 'N60', 'CHQ'],
  ['C0007', 'Orchid Electronics Trading', 'WHL', 'N30', 'TT'], ['C0008', 'Metro DIY Stores', 'RET', 'N30', 'DD'],
  ['C0009', 'Lakeside Builders', 'CON', 'N45', 'CHQ'], ['C0010', 'Sunrise Furniture Works', 'WHL', 'N15', 'TT'],
  ['C0011', 'ShopFast Online', 'ONL', 'COD', 'CARD'], ['C0012', 'Evergreen Facilities Management', 'FAC', 'N30', 'TT'],
], customerCategories);
const suppliers = await ensurePartner('/md/suppliers', [
  ['S0001', 'Contoso Supplies', 'RAW', 'N30', 'TT'], ['S0002', 'Fabrikam Metals', 'RAW', 'N45', 'TT'],
  ['S0003', 'Adventure Fasteners Inc.', 'FST', 'N30', 'TT'], ['S0004', 'Coho Steel Works', 'RAW', 'N60', 'CHQ'],
  ['S0005', 'Litware Tools Ltd.', 'TLS', 'N30', 'TT'], ['S0006', 'Proseware Electrical', 'TLS', 'N30', 'TT'],
  ['S0007', 'Tailspin Packaging', 'PKG', 'N15', 'TT'], ['S0008', 'Wide World Logistics', 'SVC', 'N30', 'DD'],
  ['S0009', 'Alpine Plastics', 'PKG', 'N45', 'TT'], ['S0010', 'Fourth Coffee Office Supply', 'SVC', 'COD', 'CASH'],
], supplierCategories);

const summary = Object.entries(counts).map(([k, v]) => `${k}=${v}`).join(', ') || 'nothing new';
console.log(`Demo master data ready (${Object.keys(customers).length} customers, ${Object.keys(suppliers).length} suppliers, ` +
  `${Object.keys(items).length} items, ${Object.keys(warehouses).length} warehouses, ${Object.keys(fundAccounts).length} fund accounts, ` +
  `${Object.keys(incomeExpense).length} income/expense categories, ${Object.keys(taxCodes).length} tax codes). Created: ${summary}`);
