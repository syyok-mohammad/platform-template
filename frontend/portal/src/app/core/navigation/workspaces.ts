/**
 * The menu. Add a screen here and in app.routes.ts. `permission` hides the item from users without it (the API still checks);
 * `module` hides it when that backend module is switched off (Modules:<name>:Enabled=false).
 */
export interface NavItem {
  labelKey: string;
  icon: string;
  route: string;
  permission?: string;
  module?: string;
  exact?: boolean;
}

export interface NavSection {
  labelKey: string;
  items: NavItem[];
}

export const NAVIGATION: NavSection[] = [
  {
    labelKey: 'nav.main',
    items: [
      { labelKey: 'nav.home', icon: 'pi pi-home', route: '/', exact: true },
      { labelKey: 'nav.dashboard', icon: 'pi pi-chart-bar', route: '/dashboard', permission: 'sample.read', module: 'sample' },
      { labelKey: 'nav.requests', icon: 'pi pi-list', route: '/requests', permission: 'sample.read', module: 'sample', exact: true },
      { labelKey: 'nav.newRequest', icon: 'pi pi-plus-circle', route: '/requests/new', permission: 'sample.write', module: 'sample' },
      { labelKey: 'nav.assistant', icon: 'pi pi-sparkles', route: '/assistant', permission: 'assistant.use', module: 'assistant' }
    ]
  },
  {
    labelKey: 'nav.administration',
    items: [{ labelKey: 'nav.users', icon: 'pi pi-users', route: '/admin/users', permission: 'platform.users.manage' }]
  }
];
