import { filterMenu, MAIN_MENU, MenuItem } from './menu';

const MENU: MenuItem[] = [
  { labelKey: 'layout.menu.home', route: '/', testId: 'home' },
  {
    labelKey: 'sal.menu.root',
    testId: 'sal',
    children: [
      { labelKey: 'sal.menu.order', route: '/sal/orders', permission: 'SAL.ORDER.VIEW', testId: 'sal-order' },
      { labelKey: 'sal.menu.quote', route: '/sal/quotes', permission: 'SAL.QUOTE.VIEW', testId: 'sal-quote' },
    ],
  },
  { labelKey: 'sys.menu.audit', route: '/sys/audit', permission: 'SYS.AUDIT.VIEW', testId: 'sys-audit' },
];

describe('menu', () => {
  it('main menu items have i18n keys in the layout scope and test ids', () => {
    for (const item of MAIN_MENU) {
      expect(item.labelKey).toMatch(/^layout\.menu\./);
      expect(item.testId).toMatch(/^layout-menu-/);
    }
  });

  it('keeps everything when every permission is granted', () => {
    expect(filterMenu(MENU, () => true)).toEqual(MENU);
  });

  it('hides items without VIEW permission', () => {
    const result = filterMenu(MENU, (code) => code === 'SAL.ORDER.VIEW');

    expect(result.map((i) => i.testId)).toEqual(['home', 'sal']);
    expect(result[1].children?.map((i) => i.testId)).toEqual(['sal-order']);
  });

  it('hides groups whose children are all hidden', () => {
    const result = filterMenu(MENU, () => false);

    expect(result.map((i) => i.testId)).toEqual(['home']);
  });

  it('keeps a group with its own route even when children are hidden', () => {
    const menu: MenuItem[] = [
      {
        labelKey: 'x',
        route: '/x',
        testId: 'x',
        children: [{ labelKey: 'y', route: '/x/y', permission: 'X.Y.VIEW', testId: 'y' }],
      },
    ];

    expect(filterMenu(menu, () => false)).toEqual([{ ...menu[0], children: [] }]);
  });

  it('shows an item that accepts any of several permissions', () => {
    const menu: MenuItem[] = [{ labelKey: 'x', route: '/x', permission: ['X.A', 'X.B'], testId: 'x' }];

    expect(filterMenu(menu, (code) => code === 'X.B').map((i) => i.testId)).toEqual(['x']);
    expect(filterMenu(menu, (code) => code === 'X.C')).toEqual([]);
  });

  it('hides a group that requires a missing permission', () => {
    const menu: MenuItem[] = [
      { labelKey: 'x', permission: 'X.VIEW', testId: 'x', children: [{ labelKey: 'y', route: '/y', testId: 'y' }] },
    ];

    expect(filterMenu(menu, () => false)).toEqual([]);
  });

  it('SD-DEL-MENU-001 hiddenWith hides an item when any listed permission is held and never grants access by itself', () => {
    const single: MenuItem[] = [{ labelKey: 'x', route: '/x/new', permission: 'X.CREATE', hiddenWith: 'X.VIEW', testId: 'x' }];
    const several: MenuItem[] = [{ ...single[0], hiddenWith: ['X.VIEW', 'X.ADMIN'] }];
    const shown = (menu: MenuItem[], ...granted: string[]) => filterMenu(menu, (code) => granted.includes(code)).length === 1;

    expect(shown(single, 'X.CREATE')).toBe(true);
    expect(shown(single, 'X.CREATE', 'X.VIEW')).toBe(false);
    expect(shown(single, 'X.VIEW')).toBe(false);
    expect(shown(single)).toBe(false);
    expect(shown(several, 'X.CREATE')).toBe(true);
    expect(shown(several, 'X.CREATE', 'X.ADMIN')).toBe(false);
    expect(shown(several, 'X.CREATE', 'X.VIEW')).toBe(false);
  });

  it('SD-DEL-MENU-002 hiddenWith on a group hides its children, and a group left without children disappears', () => {
    const child: MenuItem = { labelKey: 'y', route: '/y', testId: 'y' };

    expect(filterMenu([{ labelKey: 'x', hiddenWith: 'X.VIEW', testId: 'x', children: [child] }], () => true)).toEqual([]);
    expect(filterMenu([{ labelKey: 'x', testId: 'x', children: [{ ...child, hiddenWith: 'X.VIEW' }] }], () => true)).toEqual([]);
  });

  it('SD-DEL-MENU-003 the sales group offers either the outbound list or the direct create entry, never both', () => {
    const sales = (granted: (code: string) => boolean) => filterMenu(MAIN_MENU, granted)
      .find((item) => item.testId === 'layout-menu-sal')?.children?.map((item) => item.route)
      .filter((route) => route?.startsWith('/sal/deliveries')) ?? null;
    const only = (...codes: string[]) => sales((code) => codes.includes(code));

    expect(only('SAL.DELIVERY.CREATE')).toEqual(['/sal/deliveries/new']);
    expect(only('SAL.DELIVERY.VIEW')).toEqual(['/sal/deliveries']);
    expect(only('SAL.DELIVERY.CREATE', 'SAL.DELIVERY.VIEW')).toEqual(['/sal/deliveries']);
    expect(only('SAL.DELIVERY.EDIT')).toBeNull();
    expect(only('SAL.ORDER.VIEW')).toEqual([]);
    expect(sales(() => true)).toEqual(['/sal/deliveries']);
  });
});
