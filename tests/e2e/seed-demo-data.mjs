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
const COMPANY = 'MY01';

let headers = { 'Content-Type': 'application/json' };

async function call(method, path, body, accept = [200, 201, 204]) {
  let response;
  // The API rate-limits writes; wait for the Retry-After it sends instead of configuring the limit away.
  for (let attempt = 1; ; attempt++) {
    response = await fetch(`${root}${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    if (response.status !== 429 || attempt >= 6) break;
    await response.text();
    const seconds = Math.min(65, Math.max(1, Number(response.headers.get('retry-after')) || 10));
    await new Promise(resolve => setTimeout(resolve, seconds * 1000 + 250));
  }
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
for (const [code, rate] of [['USD', 4.465], ['HKD', 0.574], ['CNY', 0.615], ['JPY', 0.0298]]) {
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
await ensureAll('/md/asset-classes', [
  ['BLDG', 'Buildings'], ['MACH', 'Machinery'], ['VEH', 'Motor Vehicles'], ['OFF', 'Office Equipment'], ['IT', 'Computer Equipment'],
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
  ['MAIN', 'Main Warehouse', '88 Jalan Pelabuhan, Port Klang', 'Daniel Lee', '+60 3 3168 1001'],
  ['CDC', 'Central Distribution Centre', '12 Lorong Perindustrian, Bayan Lepas, Penang', 'Grace Lin', '+60 4 6430 2002'],
  ['SDC', 'Southern Distribution Centre', '5 Jalan Pelabuhan Tanjung Pelepas, Johor', 'Kevin Wu', '+60 7 5071 3003'],
  ['SPR', 'Spare Parts Store', '88 Jalan Pelabuhan, Port Klang', 'Amy Chen', '+60 3 3168 1004'],
  ['RTN', 'Returns Holding Area', '88 Jalan Pelabuhan, Port Klang', 'Brian Huang', '+60 3 3168 1005'],
], ([, name, address, contactName, phone]) => ({ name, address, contactName, phone }));

const fundAccounts = await ensureAll('/md/fund-accounts', [
  ['CASH01', 'Petty Cash - Head Office', 'MYR', 'Cash', null, null, '1101'],
  ['BANK01', 'Operating Account', 'MYR', 'Bank', 'Harbour Commercial Bank', '012-345-678901', '1102'],
  ['BANK02', 'Payroll Account', 'MYR', 'Bank', 'Harbour Commercial Bank', '012-345-678902', '1102'],
  ['BANK03', 'USD Collection Account', 'USD', 'Bank', 'Pacific Trust Bank', '889-120-004455', '1102'],
  ['CASH02', 'Petty Cash - Johor Bahru', 'MYR', 'Cash', null, null, '1101'],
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
  ['CUT-01', 'Steel Rod Cutting', 'CUT', 'HR', 65, 10], ['ASM-01', 'Tool Kit Assembly', 'ASM', 'HR', 55, 20],
  ['PKG-01', 'Carton Packing', 'PKG', 'HR', 38, 30], ['QC-01', 'Final Inspection', 'QC', 'HR', 60, 40],
  ['FIN-01', 'Zinc Plating', 'FIN', 'KG', 5, 50],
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

// ---------------------------------------------------------------------------------------------------------------------
// Demo business documents (WU-DOC-P1-DEMO-DATA-b): purchasing, inventory and sales, dated November–December 2026.
// Each module is seeded only while its first document list is still empty, so re-runs add nothing. Most documents are
// submitted (approved / posted through the normal rules); a few stay Draft so the edit pages have something to open.
// ---------------------------------------------------------------------------------------------------------------------
const isEmpty = async path => rowsOf(await get(`${path}?pageSize=1`)).length === 0;
const date = (month, day) => `2026-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
const bump = key => { counts[key] = (counts[key] ?? 0) + 1; };
const rateIdOf = async code => rowsOf(await get(`/md/tax-codes/${taxCodes[code].id}/rates?pageSize=200`))[0].id;
const inputRate = await rateIdOf('INVAT5');
const outputRate = await rateIdOf('VAT5');
const statusOf = doc => doc?.status ?? doc?.order?.status ?? doc?.document?.status;
/** Submits a document; an approval flow left active in the demo database is approved by the seed (admin) user. */
async function submit(path, doc, extra = {}) {
  await post(`${path}/${doc.id}/submit`, { version: doc.version, ...extra });
  // Submit responses differ per module; the detail always carries the lines, status and approval.
  let detail = await get(`${path}/${doc.id}`);
  if (/pending/i.test(String(statusOf(detail)))) {
    const instanceId = detail.approval?.instanceId;
    if (!instanceId) throw new Error(`${path}/${doc.id} is pending approval and has no approval instance.`);
    const tasks = rowsOf(await get('/sys/approvals/tasks?pageSize=200'));
    const task = tasks.find(t => (t.instanceId ?? t.id) === instanceId);
    if (!task) throw new Error(`${path}/${doc.id} is pending approval but the seed user has no task for it.`);
    await post(`/sys/approvals/${instanceId}/approve`, { comment: 'Approved for demo data.', version: task.version });
    detail = await get(`${path}/${doc.id}`);
  }
  return detail;
}

// Unit cost (purchase) and list price (sales) per item, in MYR (the demo company is Malaysian, ADR-294).
const prices = {
  P1001: [0.4, 0.65], P1002: [0.13, 0.23], P1003: [0.07, 0.13], P1004: [0.6, 0.98], P1005: [25.9, 37.5], P2001: [265, 389],
  P2002: [31.5, 49.9], P2003: [13.6, 22.9], P2004: [97, 142], P3001: [60, 93], P3002: [5.4, 9.3], P4001: [2.6, 4.15], K5001: [142, 229],
};
const itemCode = id => Object.keys(items).find(code => items[code].id === id);
const cost = code => prices[code][0];
const price = code => prices[code][1];

// Inventory: opening balances first (they must predate every movement), then the other stock documents.
if (await isEmpty('/inv/opening-stocks')) {
  const openings = [
    ['MAIN', 'Opening balance - Main Warehouse', [['P1001', 12000], ['P1002', 15000], ['P1003', 18000], ['P1004', 6000],
      ['P1005', 80], ['P2001', 25], ['P2002', 90], ['P2003', 140], ['P2004', 45], ['P3001', 60], ['P3002', 400], ['P4001', 2500],
      ['K5001', 20]]],
    ['CDC', 'Opening balance - Central Distribution Centre', [['P1001', 8000], ['P1002', 8000], ['P2002', 60], ['P2003', 80],
      ['P3001', 30], ['P4001', 1500]]],
    ['SDC', 'Opening balance - Southern Distribution Centre', [['P1001', 5000], ['P1004', 3000], ['P2001', 12], ['P3002', 200]]],
    ['SPR', 'Opening balance - Spare Parts Store', [['P1003', 6000], ['P3002', 150]]],
    ['RTN', 'Opening balance - Returns Holding Area', [['P2002', 4], ['P3001', 2]]],
  ];
  for (const [warehouse, remark, lines] of openings) {
    await post('/inv/opening-stocks', { requestKey: `demo-opening-${warehouse}`, openingDate: date(11, 1), remark,
      lines: lines.map(([item, quantity], i) => ({ lineNo: i + 1, itemId: items[item].id, warehouseId: warehouses[warehouse].id,
        locationId: null, quantity, unitCost: cost(item) })) });
    bump('openingStocks');
  }
}

// Purchasing: requisitions, RFQs, orders, receipts, returns and invoices.
if (await isEmpty('/pur/purchase-orders')) {
  const requisitions = [
    [date(11, 3), 'Fastener restock for Q4 contracts', [['P1001', 20000, date(11, 20)], ['P1002', 20000, date(11, 20)]], true],
    [date(11, 6), 'Tool range replenishment', [['P2001', 40, date(11, 25)], ['P2002', 120, date(11, 25)]], true],
    [date(11, 12), 'Packaging for December shipments', [['P4001', 3000, date(12, 1)]], true],
    [date(11, 24), 'Electrical accessories', [['P3001', 80, date(12, 10)], ['P3002', 500, date(12, 10)]], true],
    [date(12, 8), 'Toolbox stock for kit assembly', [['P2004', 60, date(12, 28)], ['P2003', 150, date(12, 28)]], false],
    [date(12, 16), 'Spare washers for site orders', [['P1003', 10000, date(12, 30)]], false],
  ];
  for (const [businessDate, remark, lines, approve] of requisitions) {
    const doc = await post('/pur/requisitions', { businessDate, remark, lines: lines.map(([item, quantity, requiredDate], i) =>
      ({ lineNo: i + 1, itemId: items[item].id, requiredDate, quantity, remark: null })) });
    bump('requisitions');
    if (approve) await post(`/pur/requisitions/${doc.id}/submit`, { version: doc.version });
  }

  const rfqs = [
    [date(11, 4), date(11, 11), 'Quarterly bolt pricing', [['P1001', 20000], ['P1004', 8000]], ['S0003', 'S0004'], true],
    [date(11, 10), date(11, 17), 'Cordless drill sourcing', [['P2001', 40]], ['S0005', 'S0006'], true],
    [date(11, 26), date(12, 3), 'LED work light tender', [['P3001', 80]], ['S0006', 'S0005'], true],
    [date(12, 10), date(12, 17), 'Carton supply 2027', [['P4001', 5000]], ['S0007', 'S0009'], false],
    [date(12, 17), date(12, 24), 'Toolbox alternative suppliers', [['P2004', 60]], ['S0005', 'S0001'], false],
  ];
  for (const [businessDate, replyDeadline, remark, lines, supplierCodes, send] of rfqs) {
    let rfq = await post('/pur/rfqs', { businessDate, replyDeadline, remark, supplierIds: supplierCodes.map(c => suppliers[c].id),
      lines: lines.map(([item, quantity], i) => ({ lineNo: i + 1, itemId: items[item].id, requisitionLineId: null,
        requiredDate: replyDeadline, quantity })) });
    bump('rfqs');
    if (!send) continue;
    await post(`/pur/rfqs/${rfq.id}/send?version=${rfq.version}`);
    rfq = await get(`/pur/rfqs/${rfq.id}`);
    for (const [index, supplier] of supplierCodes.entries()) {
      await post(`/pur/rfqs/${rfq.id}/quotations`, { supplierId: suppliers[supplier].id, quoteDate: replyDeadline,
        validUntil: date(12, 31), remark: index === 0 ? 'Price includes delivery to Main Warehouse.' : null,
        lines: rfq.lines.map(line => ({ rfqLineId: line.id, unitPrice: Number((cost(itemCode(line.itemId)) * (index === 0 ? 1 : 1.06)).toFixed(2)),
          currencyCode: 'MYR', taxRateId: inputRate })) });
    }
  }

  // [supplier, date, remark, lines [item, qty], submit, receive (receipt date or null), receipt submitted]
  const orders = [
    ['S0003', date(11, 5), 'Bolts and nuts, Q4 contract', [['P1001', 20000], ['P1002', 20000]], date(11, 12)],
    ['S0004', date(11, 6), 'Galvanized bolts', [['P1004', 8000], ['P1003', 15000]], date(11, 14)],
    ['S0005', date(11, 13), 'Hand tools', [['P2002', 120], ['P2003', 200]], date(11, 20)],
    ['S0006', date(11, 18), 'Cordless drills', [['P2001', 40]], date(11, 27)],
    ['S0007', date(11, 20), 'Shipping cartons', [['P4001', 3000]], date(11, 26)],
    ['S0005', date(11, 27), 'Steel toolboxes', [['P2004', 80]], date(12, 4)],
    ['S0006', date(12, 2), 'LED work lights and cable ties', [['P3001', 80], ['P3002', 500]], date(12, 9)],
    ['S0001', date(12, 9), 'Wood screws', [['P1005', 60]], 'draft'],
    ['S0002', date(12, 15), 'Bolt restock (awaiting confirmation)', [['P1001', 10000]], null, false],
    ['S0009', date(12, 18), 'Carton top-up', [['P4001', 1000]], null, false],
  ];
  const receipts = [];
  const returned = {};
  for (const [supplier, businessDate, remark, lines, receive, submitOrder = true] of orders) {
    let order = await post('/pur/purchase-orders', { supplierId: suppliers[supplier].id, businessDate, remark,
      lines: lines.map(([item, quantity], i) => ({ lineNo: i + 1, itemId: items[item].id, requisitionLineId: null, quantity,
        unitPrice: cost(item), currencyCode: 'MYR', taxRateId: inputRate })) });
    bump('purchaseOrders');
    if (!submitOrder) continue;
    order = await submit('/pur/purchase-orders', order);
    if (!receive) continue;
    const draftOnly = receive === 'draft';
    const receiptDate = draftOnly ? date(12, 17) : receive;
    let receipt = await post('/pur/purchase-receipts', { purchaseOrderId: order.id, businessDate: receiptDate,
      lines: order.lines.map((line, i) => ({ lineNumber: i + 1, purchaseOrderLineId: line.id, quantity: Number(line.quantity),
        warehouseId: warehouses[i % 2 === 0 ? 'MAIN' : 'CDC'].id, tracking: null })) });
    bump('purchaseReceipts');
    if (draftOnly) continue;
    receipt = await submit('/pur/purchase-receipts', receipt);
    receipts.push({ order, receipt, supplier, receiptDate });
  }

  // Returns: three posted and one draft, from different posted receipts.
  for (const [index, [businessDate, ratio, submitReturn]] of [[date(11, 22), 0.02, true], [date(11, 28), 0.05, true],
    [date(12, 6), 0.05, true], [date(12, 18), 0.02, false]].entries()) {
    const { order } = receipts[index];
    const source = rowsOf(await get(`/pur/purchase-returns/source-lines?purchaseOrderId=${order.id}`));
    const line = source[0];
    const quantity = Math.max(1, Math.round(Number(line.returnableQuantity ?? line.quantity) * ratio));
    returned[line.receiptLineId ?? line.id] = quantity;
    const doc = await post('/pur/purchase-returns', { purchaseOrderId: order.id, businessDate,
      lines: [{ lineNumber: 1, receiptLineId: line.receiptLineId ?? line.id, quantity, warehouseId: null, tracking: null }] });
    bump('purchaseReturns');
    if (submitReturn) await submit('/pur/purchase-returns', doc);
  }

  // Invoices: posted for the first receipts, the last two left as drafts. Amounts follow the 4-decimal rounding rule.
  const round4 = value => Math.round(value * 10000) / 10000;
  for (const [index, { order, receipt, supplier, receiptDate }] of receipts.slice(1, 6).entries()) {
    const detail = await get(`/pur/purchase-receipts/${receipt.id}`);
    const orderLines = Object.fromEntries(order.lines.map(l => [l.id, l]));
    const invoiceDate = date(Number(receiptDate.slice(5, 7)), Math.min(28, Number(receiptDate.slice(8)) + 2));
    let invoice = await post('/pur/invoices', { supplierId: suppliers[supplier].id, purchaseOrderId: order.id, currency: 'MYR',
      businessDate: invoiceDate, supplierInvoiceNumber: `${supplier}-INV-${2611 + index}`,
      lines: detail.lines.map((line, i) => {
        const quantity = Number(line.quantity) - (returned[line.id] ?? 0);
        const unitPrice = Number(orderLines[line.purchaseOrderLineId].unitPrice);
        const net = round4(quantity * unitPrice);
        const tax = round4(net * 5 / 100);
        return { lineNumber: i + 1, receiptLineId: line.id, quantity, unitPrice, taxRatePercent: 5, net, tax, gross: round4(net + tax) };
      }) });
    bump('purchaseInvoices');
    if (index >= 3) continue;
    invoice = await post(`/pur/invoices/${invoice.id}/match?version=${invoice.version}`);
    await post(`/pur/invoices/${invoice.id}/post?version=${invoice.version}`);
  }
}

const stockLine = (lineNo, item, warehouse, quantity) => ({ lineNo, itemId: items[item].id, warehouseId: warehouses[warehouse].id,
  locationId: null, quantity, unitCost: cost(item), tracking: null });
async function stockDocuments(path, rows, toBody) {
  for (const [submitIt, ...row] of rows) {
    const doc = await post(path, toBody(...row));
    bump(path);
    if (submitIt) await submit(path, doc);
  }
}
if (await isEmpty('/inv/other-receipts')) {
  await stockDocuments('/inv/other-receipts', [
    [true, date(11, 9), 'Free samples received from Litware Tools', [['P2003', 'MAIN', 10]]],
    [true, date(11, 16), 'Found during warehouse re-layout', [['P1002', 'CDC', 500], ['P1003', 'CDC', 800]]],
    [true, date(11, 30), 'Customer returned packaging', [['P4001', 'RTN', 120]]],
    [true, date(12, 7), 'Promotional stock from VoltLine', [['P3002', 'MAIN', 50]]],
    [false, date(12, 16), 'Consignment stock to verify', [['P3001', 'SDC', 6]]],
    [false, date(12, 18), 'Trade show returns', [['P2001', 'MAIN', 2], ['P2002', 'MAIN', 5]]],
  ], (businessDate, remark, lines) => ({ businessDate, remark,
    lines: lines.map(([item, warehouse, quantity], i) => stockLine(i + 1, item, warehouse, quantity)) }));
}
if (await isEmpty('/inv/other-issues')) {
  await stockDocuments('/inv/other-issues', [
    [true, date(11, 10), 'Samples for Summit Construction tender', [['P1004', 'MAIN', 50]]],
    [true, date(11, 19), 'Damaged in transit - written off', [['P4001', 'CDC', 40]]],
    [true, date(12, 3), 'Internal use - maintenance team', [['P2002', 'MAIN', 3], ['P2003', 'MAIN', 3]]],
    [true, date(12, 11), 'Display units for showroom', [['P3001', 'MAIN', 4]]],
    [false, date(12, 17), 'Scrap of rusted bolts', [['P1001', 'SDC', 200]]],
    [false, date(12, 18), 'Charity donation - tool kits', [['K5001', 'MAIN', 2]]],
  ], (businessDate, remark, lines) => ({ businessDate, remark,
    lines: lines.map(([item, warehouse, quantity], i) => stockLine(i + 1, item, warehouse, quantity)) }));
}
if (await isEmpty('/inv/transfers')) {
  await stockDocuments('/inv/transfers', [
    [true, date(11, 8), 'Replenish Central DC fasteners', [['P1001', 'MAIN', 'CDC', 3000], ['P1002', 'MAIN', 'CDC', 3000]]],
    [true, date(11, 17), 'Move drills to Johor Bahru', [['P2001', 'MAIN', 'SDC', 8]]],
    [true, date(11, 25), 'Spare washers to parts store', [['P1003', 'MAIN', 'SPR', 2000]]],
    [true, date(12, 5), 'Cartons to Southern DC', [['P4001', 'MAIN', 'SDC', 600]]],
    [false, date(12, 15), 'Rebalance work lights', [['P3001', 'MAIN', 'CDC', 10]]],
    [false, date(12, 18), 'Return repaired hammers', [['P2002', 'RTN', 'MAIN', 4]]],
  ], (businessDate, remark, lines) => ({ businessDate, remark, lines: lines.map(([item, from, to, quantity], i) => ({ lineNo: i + 1,
    itemId: items[item].id, sourceWarehouseId: warehouses[from].id, sourceLocationId: null,
    destinationWarehouseId: warehouses[to].id, destinationLocationId: null, quantity })) }));
}
// Starter Tool Kit = hammer + measuring tape + steel toolbox.
const kitParts = ['P2002', 'P2003', 'P2004'];
if (await isEmpty('/inv/assemblies')) {
  await stockDocuments('/inv/assemblies', [
    [true, date(11, 14), 'Kit build for Metro DIY promotion', 15], [true, date(11, 28), 'Kit build for December catalogue', 10],
    [true, date(12, 10), 'Kit build for ShopFast online orders', 8], [false, date(12, 17), 'Planned kit build', 12],
    [false, date(12, 18), 'Holiday gift kit build', 6],
  ], (businessDate, remark, quantity) => ({ businessDate, remark,
    finished: { lineNo: 1, itemId: items.K5001.id, warehouseId: warehouses.MAIN.id, locationId: null, quantity },
    components: kitParts.map((item, i) => ({ lineNo: i + 2, itemId: items[item].id, warehouseId: warehouses.MAIN.id,
      locationId: null, quantity })) }));
}
if (await isEmpty('/inv/disassemblies')) {
  await stockDocuments('/inv/disassemblies', [
    [true, date(11, 21), 'Break kits for single tool orders', 3], [true, date(12, 4), 'Unpack damaged kit boxes', 2],
    [true, date(12, 12), 'Toolboxes needed separately', 2], [false, date(12, 17), 'Planned kit breakdown', 2],
    [false, date(12, 18), 'Inspection of returned kits', 1],
  ], (businessDate, remark, quantity) => ({ businessDate, remark,
    finished: { lineNo: 1, itemId: items.K5001.id, warehouseId: warehouses.MAIN.id, locationId: null, quantity, allocationWeight: null },
    components: kitParts.map((item, i) => ({ lineNo: i + 2, itemId: items[item].id, warehouseId: warehouses.MAIN.id,
      locationId: null, quantity, allocationWeight: [22, 10, 68][i] })) }));
}

// Sales: price rules, credit limits, quotations, orders, deliveries, invoices and returns.
if (await isEmpty('/sal/price-rules')) {
  for (const item of ['P1001', 'P1002', 'P1003', 'P1004', 'P1005', 'P2001', 'P2002', 'P2003', 'P2004', 'P3001', 'P3002', 'P4001', 'K5001']) {
    await post('/sal/price-rules', { itemId: items[item].id, customerId: null, currencyCode: 'MYR', validFrom: date(1, 1),
      validTo: date(12, 31), unitPrice: price(item), discountCeiling: item === 'K5001' ? 15 : 10 });
    bump('priceRules');
  }
}
for (const customer of Object.values(customers)) {
  const limits = rowsOf(await get(`/ar/credit-limits?customerId=${customer.id}&pageSize=50`)).filter(l => l.customerId === customer.id);
  if (limits.length) continue;
  await post('/ar/credit-limits', { customerId: customer.id, effectiveFrom: date(1, 1), effectiveTo: date(12, 31),
    amount: customer.code === 'C0011' ? 70000 : 420000 });
  bump('creditLimits');
}
if (await isEmpty('/sal/orders')) {
  const salesLine = (lineNo, item, quantity, discountRate = 0) => ({ lineNo, itemId: items[item].id, quantity, unitPrice: price(item),
    discountRate, taxRateId: outputRate });
  const quotations = [
    ['C0001', date(11, 4), 'Q4 replenishment proposal', [['P1001', 5000], ['P1002', 5000, 5]], true],
    ['C0003', date(11, 7), 'Site fastener package', [['P1004', 2000, 8], ['P1003', 4000]], true],
    ['C0008', date(11, 18), 'Holiday promotion kits', [['K5001', 20, 10], ['P2003', 40]], true],
    ['C0005', date(11, 25), 'Distributor tool range', [['P2001', 10], ['P2002', 30, 5]], true],
    ['C0012', date(12, 2), 'Facility maintenance supplies', [['P3001', 12], ['P3002', 60]], true],
    ['C0006', date(12, 9), 'Engineering site lighting', [['P3001', 20, 5]], true],
    ['C0010', date(12, 16), 'Packaging for furniture line', [['P4001', 400]], false],
    ['C0002', date(12, 18), 'Retail shelf restock', [['P2002', 24], ['P2003', 36]], false],
  ];
  const approvedQuotes = [];
  for (const [customer, businessDate, remark, lines, approve] of quotations) {
    const doc = await post('/sal/quotations', { customerId: customers[customer].id, businessDate, expiryDate: date(12, 31), remark,
      lines: lines.map(([item, quantity, discount], i) => ({ ...salesLine(i + 1, item, quantity, discount ?? 0), currencyCode: 'MYR' })) });
    bump('quotations');
    if (approve) approvedQuotes.push(await submit('/sal/quotations', doc));
  }

  // Orders: four converted from approved quotations, the rest entered directly; two stay Draft.
  const orders = [];
  for (const quote of approvedQuotes.slice(0, 4)) {
    const order = await post(`/sal/orders/from-quotation/${quote.id}`);
    bump('salesOrders');
    orders.push(order);
  }
  for (const [customer, businessDate, remark, lines] of [
    ['C0004', date(11, 12), 'Weekly store order', [['P2003', 30], ['P3002', 80]]],
    ['C0007', date(11, 19), 'Cable ties for export batch', [['P3002', 120]]],
    ['C0009', date(11, 26), 'Lakeside phase 2 fasteners', [['P1001', 4000], ['P1004', 1500]]],
    ['C0011', date(12, 3), 'Online flash sale', [['P2002', 20], ['K5001', 6]]],
    ['C0001', date(12, 15), 'Year-end top-up (pending customer PO)', [['P1005', 10]]],
    ['C0003', date(12, 18), 'Site lighting (awaiting drawings)', [['P3001', 8]]],
  ]) {
    orders.push(await post('/sal/orders', { customerId: customers[customer].id, businessDate, currencyCode: 'MYR', remark,
      lines: lines.map(([item, quantity], i) => salesLine(i + 1, item, quantity)) }));
    bump('salesOrders');
  }
  const approvedOrders = [];
  for (const order of orders.slice(0, 8)) {
    const result = await submit('/sal/orders', order);
    approvedOrders.push(result.order ?? result);
  }

  // Deliveries: six posted and one draft, shipped from the Main Warehouse.
  const deliveries = [];
  for (const [index, order] of approvedOrders.slice(0, 7).entries()) {
    const detail = await get(`/sal/orders/${order.id}`);
    const businessDate = date(Number(detail.businessDate.slice(5, 7)), Math.min(28, Number(detail.businessDate.slice(8)) + 3));
    let delivery = await post('/sal/deliveries', { orderId: order.id, businessDate, lines: detail.lines.map((line, i) => ({ lineNo: i + 1,
      orderLineId: line.id, warehouseId: warehouses.MAIN.id, locationId: null, quantity: Number(line.quantity), tracking: null })) });
    bump('deliveries');
    if (index === 6) continue;
    delivery = await submit('/sal/deliveries', delivery);
    deliveries.push({ delivery: await get(`/sal/deliveries/${delivery.id}`), businessDate });
  }

  // Invoices for the first five posted deliveries (issued and posted in one call).
  const invoices = [];
  for (const [index, { delivery, businessDate }] of deliveries.slice(0, 5).entries()) {
    const invoice = await post('/sal/invoices', { requestKey: `demo-sales-invoice-${index + 1}`,
      businessDate: date(Number(businessDate.slice(5, 7)), Math.min(28, Number(businessDate.slice(8)) + 1)),
      lines: delivery.lines.map((line, i) => ({ lineNo: i + 1, deliveryLineId: line.id, quantity: Number(line.quantity) })) });
    bump('salesInvoices');
    invoices.push(invoice);
  }

  // Returns: billed returns against issued invoices and one unbilled return; the last stays Draft.
  const returns = [
    [deliveries[0], invoices[0], date(11, 20), 'Wrong thread size returned', 0.01, true],
    [deliveries[2], invoices[2], date(12, 1), 'Damaged kit packaging', 0.1, true],
    [deliveries[5], null, date(12, 12), 'Excess quantity shipped', 0.1, true],
    [deliveries[3], invoices[3], date(12, 18), 'Customer reported faulty drill', 0.1, false],
  ];
  for (const [index, [{ delivery }, invoice, businessDate, remark, ratio, submitReturn]] of returns.entries()) {
    const line = delivery.lines[0];
    const quantity = Math.max(1, Math.round(Number(line.quantity) * ratio));
    const invoiceLine = invoice?.lines.find(l => l.deliveryLineId === line.id);
    const doc = await post('/sal/returns', { requestKey: `demo-sales-return-${index + 1}`, businessDate, remark,
      lines: [{ lineNo: 1, deliveryLineId: line.id, warehouseId: warehouses.RTN.id, locationId: null,
        unbilledQuantity: invoiceLine ? 0 : quantity, billed: invoiceLine ? [{ invoiceLineId: invoiceLine.id, quantity }] : [] }] });
    bump('salesReturns');
    if (submitReturn) await submit('/sal/returns', doc);
  }
}

// Stocktakes last: a posted count needs a snapshot no later movement has made stale.
if (await isEmpty('/inv/stocktakes')) {
  for (const [warehouse, businessDate, remark, post_] of [
    ['SPR', date(11, 29), 'Month-end count - spare parts', true], ['RTN', date(11, 30), 'Month-end count - returns area', true],
    ['SDC', date(12, 14), 'Cycle count - Southern DC', true], ['CDC', date(12, 18), 'Year-end count - Central DC', false],
    ['MAIN', date(12, 19), 'Year-end count - Main Warehouse', false],
  ]) {
    let doc = await post('/inv/stocktakes', { businessDate, remark, scope: { warehouseIds: [warehouses[warehouse].id],
      categoryIds: null, itemIds: null } });
    bump('stocktakes');
    if (!post_) continue;
    doc = await call('PUT', `/inv/stocktakes/${doc.id}`, { businessDate, remark, version: doc.version,
      lines: doc.lines.map((line, i) => ({ lineId: line.id, countedQuantity: Math.max(0, Number(line.bookQuantity) - (i === 0 ? 2 : 0)) })) });
    await submit('/inv/stocktakes', doc);
  }
}

// ---------------------------------------------------------------------------------------------------------------------
// Lot / serial tracking and safety stock (WU-DOC-P1-DEMO-DATA-d): two tracked items received into the Spare Parts Store
// with lot and serial numbers, part of them issued again, so Lot/Serial Trace (4.21) has stock and movement history;
// safety stock thresholds for a few items, some of them below the minimum (4.24). Seeded only while still missing.
// ---------------------------------------------------------------------------------------------------------------------
const trackedItems = {
  P6001: await ensure('/md/items', 'P6001', { name: 'Thread Locker Adhesive 50 ml', specification: 'Medium strength, blue',
    baseUomId: uoms.PCS.id, brandId: brands.ACME.id, categoryId: itemCategories.FST.id, trackingMode: 'Lot' }),
  P6002: await ensure('/md/items', 'P6002', { name: 'Laser Distance Meter 50 m', specification: 'IP54, with carry pouch',
    baseUomId: uoms.PCS.id, brandId: brands.TITAN.id, categoryId: itemCategories.TLS.id, trackingMode: 'Serial' }),
};
const hasLots = rowsOf(await get(`/inv/tracking/lots?itemId=${trackedItems.P6001.id}&pageSize=1`)).length > 0;
const hasSerials = rowsOf(await get(`/inv/tracking/serials?itemId=${trackedItems.P6002.id}&pageSize=1`)).length > 0;
if (!hasLots && !hasSerials) {
  const serials = ['LDM50-260101', 'LDM50-260102', 'LDM50-260103', 'LDM50-260104'];
  const receipt = await post('/inv/other-receipts', { businessDate: date(12, 19), remark: 'Tracked stock received from Litware Tools',
    lines: [
      { lineNo: 1, itemId: trackedItems.P6001.id, warehouseId: warehouses.SPR.id, locationId: null, quantity: 200, unitCost: 18.5,
        tracking: [
          { lotNo: 'TLA-2610-A', serialNo: null, quantity: 120, manufactureDate: '2026-10-12', expiryDate: '2028-10-11' },
          { lotNo: 'TLA-2611-B', serialNo: null, quantity: 80, manufactureDate: '2026-11-20', expiryDate: '2028-11-19' },
        ] },
      { lineNo: 2, itemId: trackedItems.P6002.id, warehouseId: warehouses.SPR.id, locationId: null, quantity: serials.length,
        unitCost: 410, tracking: serials.map(serialNo => ({ lotNo: null, serialNo, quantity: 1 })) },
    ] });
  bump('/inv/other-receipts');
  await submit('/inv/other-receipts', receipt);
  const issue = await post('/inv/other-issues', { businessDate: date(12, 20), remark: 'Issued to the site maintenance team',
    lines: [
      { lineNo: 1, itemId: trackedItems.P6001.id, warehouseId: warehouses.SPR.id, locationId: null, quantity: 30, unitCost: 18.5,
        tracking: [{ lotNo: 'TLA-2610-A', serialNo: null, quantity: 30 }] },
      { lineNo: 2, itemId: trackedItems.P6002.id, warehouseId: warehouses.SPR.id, locationId: null, quantity: 1, unitCost: 410,
        tracking: [{ lotNo: null, serialNo: serials[0], quantity: 1 }] },
    ] });
  bump('/inv/other-issues');
  await submit('/inv/other-issues', issue);
}

if (rowsOf(await get('/inv/safety-stock-thresholds?pageSize=1')).length === 0) {
  for (const [item, warehouse, minimumQuantity] of [
    ['P1001', 'MAIN', 5000], ['P1005', 'MAIN', 150], ['P2001', 'MAIN', 120], ['P2002', 'MAIN', 40], ['P3001', 'CDC', 60],
    ['P3002', 'MAIN', 150], ['P4001', 'MAIN', 800], ['K5001', 'MAIN', 10],
  ]) {
    await post('/inv/safety-stock-thresholds', { itemId: items[item].id, warehouseId: warehouses[warehouse].id, minimumQuantity });
    bump('safetyStock');
  }
}

// ---------------------------------------------------------------------------------------------------------------------
// Demo finance documents (WU-DOC-P1-DEMO-DATA-c1): cash openings, customer collections and their settlements, supplier
// payments and their write-offs, other collections and other payments, dated November–December 2026. Each list is
// seeded only while it is empty; a few documents stay Draft so the edit pages have something to open.
// ---------------------------------------------------------------------------------------------------------------------
/** Submits an FI document; when an approval flow leaves it Pending, the seed (admin) user approves its task. */
async function fiSubmit(path, doc) {
  const result = await post(`${path}/${doc.id}/submit`, { version: doc.version });
  if (!/"Pending"/.test(JSON.stringify(result))) return result;
  const task = rowsOf(await get('/sys/approvals/tasks?pageSize=200'))
    .find(t => t.documentId === doc.id && (!doc.documentNo || t.documentNo === doc.documentNo));
  if (!task) throw new Error(`${path}/${doc.id} is pending approval but the seed user has no task for it.`);
  await post(`/sys/approvals/${task.instanceId}/approve`, { comment: 'Approved for demo data.', version: task.version });
  return result;
}
const money = value => Number(Number(value).toFixed(2));

// Cash openings come first: an opening cannot be added once the fund account has posted cash book lines.
const equity = accounts['3101'] ?? rowsOf(await get('/md/accounts')).find(a => a.code === '3101');
for (const [fund, amount, submitIt] of [['BANK01', 685000, true], ['BANK02', 178000, true], ['CASH01', 12000, true],
  ['CASH02', 4500, false]]) {
  const fundAccountId = fundAccounts[fund].id;
  // The opening is dated on the first day of the first open GL period (2026-11), before every demo movement.
  const body = { effectiveDate: date(11, 1), amount, offsetAccountId: equity.id };
  const existing = await call('GET', `/cm/cash-openings/${fundAccountId}`, undefined, [200, 404]);
  let opening;
  if (existing?.fundAccountId === fundAccountId) {
    // A Draft left by an interrupted run is brought up to date and submitted; anything further along is kept.
    if (existing.status !== 'Draft' || !submitIt) continue;
    opening = await call('PUT', `/cm/cash-openings/${fundAccountId}`, { version: existing.version, ...body });
  } else {
    opening = await post('/cm/cash-openings', { fundAccountId, ...body });
    bump('cashOpenings');
  }
  if (!submitIt) continue;
  const result = await post(`/cm/cash-openings/${fundAccountId}/submit`, { version: opening.version });
  if (/"Pending"/.test(JSON.stringify(result))) {
    const task = rowsOf(await get('/sys/approvals/tasks?pageSize=200')).find(t => t.documentId === opening.id);
    if (!task) throw new Error(`Cash opening ${fund} is pending approval but the seed user has no task for it.`);
    await post(`/sys/approvals/${task.instanceId}/approve`, { comment: 'Approved for demo data.', version: task.version });
  }
}

// Customer collections: one receipt per customer with open receivables; most are settled in full, one partly, and
// the last receipt and settlement stay Draft. Bank references look like real transfer slips.
if (await isEmpty('/ar/sales-collections')) {
  const open = [];
  for (const code of Object.keys(customers)) {
    const rows = rowsOf(await get(`/ar/collection-settlements/open-receivables?customerId=${customers[code].id}&pageSize=50`));
    if (rows.length) open.push({ code, rows });
  }
  const days = [8, 11, 14, 17, 19];
  const posted = [];
  for (const [index, { code, rows }] of open.slice(0, 5).entries()) {
    const total = rows.reduce((sum, row) => sum + Number(row.openAmount), 0);
    // The fourth customer pays on account only part of what is due; the others pay the full balance.
    const amount = index === 3 ? money(total * 0.6) : money(total);
    const receipt = await post('/ar/sales-collections', { customerId: customers[code].id, businessDate: date(12, days[index]),
      amount, bankAccountId: fundAccounts.BANK01.id,
      bankReference: `TT-2612${String(days[index]).padStart(2, '0')}-${code}`, remark: `Payment received from ${customers[code].name}` });
    bump('salesCollections');
    if (index === 4) continue;
    await fiSubmit('/ar/sales-collections', receipt);
    posted.push({ receipt, rows, amount });
  }
  // A receipt without an invoice yet: an advance payment that stays unapplied.
  if (customers.C0010) {
    const advance = await post('/ar/sales-collections', { customerId: customers.C0010.id, businessDate: date(12, 18),
      amount: 3500, bankAccountId: fundAccounts.BANK01.id, bankReference: 'TT-261218-ADV', remark: 'Advance payment for January order' });
    bump('salesCollections');
    await fiSubmit('/ar/sales-collections', advance);
  }
  for (const [index, { receipt, rows, amount }] of posted.entries()) {
    let left = amount;
    const lines = [];
    for (const row of rows) {
      if (left <= 0) break;
      const applied = money(Math.min(left, Number(row.openAmount)));
      lines.push({ receivableId: row.receivableId, amount: applied });
      left = money(left - applied);
    }
    const settlement = await post('/ar/collection-settlements', { receiptId: receipt.id,
      businessDate: receipt.businessDate, lines, remark: `Applied to invoices of ${receipt.customerName ?? 'customer'}` });
    bump('collectionSettlements');
    if (index < posted.length - 1) await fiSubmit('/ar/collection-settlements', settlement);
  }
}

// Supplier payments against posted purchase invoices, then write-offs; the last of each stays Draft.
if (await isEmpty('/ap/purchase-payments')) {
  const open = [];
  for (const code of Object.keys(suppliers)) {
    const rows = rowsOf(await get(`/ap/purchase-sources?supplierId=${suppliers[code].id}&openOnly=true&pageSize=50`))
      .filter(row => row.payableId && Number(row.openBaseAmount) > 0);
    if (rows.length) open.push({ code, rows });
  }
  const days = [5, 10, 15, 18];
  const posted = [];
  for (const [index, { code, rows }] of open.slice(0, 4).entries()) {
    const total = rows.reduce((sum, row) => sum + Number(row.openBaseAmount), 0);
    const amount = index === 1 ? money(total * 0.5) : money(total);
    const payment = await post('/ap/purchase-payments', { supplierId: suppliers[code].id, bankAccountId: fundAccounts.BANK01.id,
      bankReference: `PAY-2612${String(days[index]).padStart(2, '0')}-${code}`, businessDate: date(12, days[index]), amount,
      remark: `Settlement of ${suppliers[code].name} invoices` });
    bump('purchasePayments');
    // The last payment stays Draft (when there is more than one supplier to pay).
    if (index > 0 && index === Math.min(open.length, 4) - 1) continue;
    await fiSubmit('/ap/purchase-payments', payment);
    posted.push({ payment, rows, amount });
  }
  for (const [index, { payment, rows, amount }] of posted.entries()) {
    let left = amount;
    const lines = [];
    for (const row of rows) {
      if (left <= 0) break;
      const applied = money(Math.min(left, Number(row.openBaseAmount)));
      lines.push({ payableId: row.payableId, amount: applied });
      left = money(left - applied);
    }
    const settlement = await post('/ap/payment-settlements', { paymentId: payment.id, businessDate: payment.businessDate, lines,
      remark: 'Payment applied to supplier invoices' });
    bump('paymentSettlements');
    if (index < posted.length - 1 || posted.length === 1) await fiSubmit('/ap/payment-settlements', settlement);
  }
}

// Other collections / payments post to the GL account mapped to their category (interfaces 5.30 / 5.27); map each
// demo category to the ledger account it was created with.
const ledgerOf = Object.fromEntries([
  ['OTHINC', '4201'], ['INTINC', '4202'], ['SCRAP', '4201'], ['FRT', '6201'], ['UTIL', '6202'], ['OFFICE', '6203'],
  ['BANKFEE', '6204'], ['RENT', '6102'],
].map(([code, account]) => [incomeExpense[code].id, account]));
for (const [mapPath, field] of [['/gl/other-collection-account-map', 'incomeAccountCode'],
  ['/gl/other-payment-account-map', 'expenseAccountCode']]) {
  for (const row of rowsOf(await get(mapPath))) {
    const categoryId = row.incomeCategoryId ?? row.expenseCategoryId;
    if (row.configured || !ledgerOf[categoryId]) continue;
    await call('PUT', `${mapPath}/${categoryId}`, { version: row.version, [field]: ledgerOf[categoryId] });
    bump(mapPath);
  }
}

if (await isEmpty('/ar/other-collections')) {
  for (const [month, day, payer, category, fund, amount, reference, remark, submitIt] of [
    [11, 6, 'Harbour Commercial Bank', 'INTINC', 'BANK01', 545.2, 'INT-202611', 'November deposit interest', true],
    [11, 12, 'GreenCycle Metal Recycling', 'SCRAP', 'CASH01', 1750, 'RCPT-8812', 'Sale of steel offcuts', true],
    [11, 20, 'Wide World Logistics', 'OTHINC', 'BANK01', 780, 'CR-261120', 'Refund of overcharged freight', true],
    [12, 4, 'Harbour Commercial Bank', 'INTINC', 'BANK02', 175.35, 'INT-202612', 'December payroll account interest', true],
    [12, 15, 'Metro DIY Stores', 'OTHINC', 'BANK01', 1150, 'TT-261215-SHELF', 'Shelf display fee', false],
    [12, 18, 'GreenCycle Metal Recycling', 'SCRAP', 'CASH02', 445, 'RCPT-8930', 'Scrap cartons and pallets', false],
  ]) {
    const doc = await post('/ar/other-collections', { payerDescription: payer, incomeCategoryId: incomeExpense[category].id,
      bankAccountId: fundAccounts[fund].id, bankReference: reference, businessDate: date(month, day), amount, remark });
    bump('otherCollections');
    if (submitIt) await fiSubmit('/ar/other-collections', doc);
  }
}

if (await isEmpty('/ap/other-payments')) {
  for (const [month, day, payee, category, fund, amount, reference, remark, submitIt] of [
    [11, 5, 'KL Sentral Property Management', 'RENT', 'BANK01', 17000, 'TT-261105-RENT', 'November office rent', true],
    [11, 15, 'Tenaga Nasional Berhad', 'UTIL', 'BANK01', 2635.8, 'DD-261115', 'Electricity - head office', true],
    [11, 22, 'Wide World Logistics', 'FRT', 'BANK01', 1330, 'TT-261122-FRT', 'Inbound freight - Coho Steel', true],
    [12, 1, 'Fourth Coffee Office Supply', 'OFFICE', 'CASH01', 465.9, 'RCPT-0412', 'Printer paper and toner', true],
    [12, 5, 'KL Sentral Property Management', 'RENT', 'BANK01', 17000, 'TT-261205-RENT', 'December office rent', true],
    [12, 10, 'Harbour Commercial Bank', 'BANKFEE', 'BANK01', 64, 'FEE-202612', 'Remittance charges', true],
    [12, 16, 'Tenaga Nasional Berhad', 'UTIL', 'BANK01', 2702.45, 'DD-261216', 'Electricity - head office', false],
    [12, 18, 'Wide World Logistics', 'FRT', 'CASH02', 370, 'RCPT-0587', 'Courier to Johor Bahru', false],
  ]) {
    const doc = await post('/ap/other-payments', { payeeDescription: payee, expenseCategoryId: incomeExpense[category].id,
      bankAccountId: fundAccounts[fund].id, bankReference: reference, businessDate: date(month, day), amount, remark });
    bump('otherPayments');
    if (submitIt) await fiSubmit('/ap/other-payments', doc);
  }
}

// ---------------------------------------------------------------------------------------------------------------------
// System settings (WU-DOC-P1-DEMO-DATA-d): company print details (7.51), branch and parent department for the MY01
// departments (7.55), and one purchase requisition left waiting in the admin's approval inbox (7.65). The approval flow is
// created last so the documents above are never held by it. Submitting that requisition also gives the admin an approval
// notification (7.70), published by the approval engine.
// ---------------------------------------------------------------------------------------------------------------------
const printValues = {
  'SYS.PRINT_ADDRESS': 'Level 12, Menara Acme, 88 Jalan Sultan Ismail, Kuala Lumpur',
  'SYS.PRINT_POSTAL_CODE': '50250',
  'SYS.PRINT_PHONE': '+60 3 2141 8800',
  'SYS.PRINT_FAX': '+60 3 2141 8801',
  'SYS.PRINT_PURCHASE_ORDER_FOOTER': 'Please quote our purchase order number on every delivery order and invoice.',
  'SYS.PRINT_SALES_DELIVERY_FOOTER': 'Goods received in good order and condition. Please check, sign and return one copy.',
};
const printUpdates = rowsOf(await get('/sys/parameters?module=SYS'))
  .filter(p => printValues[p.key] && !p.value)
  .map(p => ({ key: p.key, value: printValues[p.key], version: p.version }));
if (printUpdates.length) {
  await call('PUT', '/sys/parameters', { items: printUpdates });
  counts.printSettings = printUpdates.length;
}

const branches = Object.fromEntries(rowsOf(await get('/sys/branches?pageSize=200')).map(b => [b.code, b]));
const departments = Object.fromEntries(rowsOf(await get('/sys/departments?pageSize=200')).map(d => [d.code, d]));
for (const [code, branch, parent] of [
  ['ADM', 'KUL', null], ['FIN', 'KUL', 'ADM'], ['HR', 'KUL', 'ADM'], ['SAL', 'KUL', null], ['PUR', 'KUL', null],
  ['WH', 'PEN', 'PUR'], ['PRD', 'JHB', null],
]) {
  const department = departments[code];
  if (!department || !branches[branch] || department.branchId || department.parentDepartmentId) continue;
  departments[code] = await call('PUT', `/sys/departments/${department.id}`, { name: department.name, branchId: branches[branch].id,
    parentDepartmentId: parent ? departments[parent]?.id ?? null : null, isActive: department.isActive, version: department.version });
  bump('departments');
}

const requisitionType = 'PUR.REQUISITION';
let pendingTasks = rowsOf(await get('/sys/approvals/tasks?pageSize=200')).filter(t => t.documentType === requisitionType);
// A requisition left pending before the approval engine published notifications has none: approve it (the admin's own
// decision notifies nobody) and submit a fresh one below so the inbox has its notification.
if (pendingTasks.length && !((await get('/sys/notifications?pageSize=1'))?.totalCount > 0)) {
  for (const task of pendingTasks)
    await post(`/sys/approvals/${task.instanceId}/approve`, { comment: 'Approved for demo data.', version: task.version });
  pendingTasks = [];
}
if (!pendingTasks.length) {
  const flows = rowsOf(await get('/sys/approval-flows?pageSize=200'));
  if (!flows.some(f => f.documentType === requisitionType)) {
    const seedUser = rowsOf(await get('/sys/users?pageSize=200')).find(u => u.username === username);
    if (!seedUser) throw new Error(`User ${username} is missing from the user list.`);
    await post('/sys/approval-flows', { documentType: requisitionType, name: 'Purchase requisition approval', allowSelfApproval: true,
      steps: [{ name: 'Purchasing manager', approverType: 'User', roleId: null, userId: seedUser.id, minAmount: null }] });
    bump('approvalFlows');
  }
  const requisition = await post('/pur/requisitions', { businessDate: date(12, 21), remark: 'Work lights for the Penang branch warehouse',
    lines: [{ lineNo: 1, itemId: items.P3001.id, requiredDate: date(12, 31), quantity: 24, remark: null },
      { lineNo: 2, itemId: items.P3002.id, requiredDate: date(12, 31), quantity: 100, remark: null }] });
  bump('requisitions');
  await post(`/pur/requisitions/${requisition.id}/submit`, { version: requisition.version });
}

const summary = Object.entries(counts).map(([k, v]) => `${k}=${v}`).join(', ') || 'nothing new';
console.log(`Demo master data ready (${Object.keys(customers).length} customers, ${Object.keys(suppliers).length} suppliers, ` +
  `${Object.keys(items).length} items, ${Object.keys(warehouses).length} warehouses, ${Object.keys(fundAccounts).length} fund accounts, ` +
  `${Object.keys(incomeExpense).length} income/expense categories, ${Object.keys(taxCodes).length} tax codes). Created: ${summary}`);
