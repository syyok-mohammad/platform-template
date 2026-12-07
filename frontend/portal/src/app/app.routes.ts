import { Routes } from '@angular/router';
import { authGuard, permissionGuard } from './core/auth/auth.guard';

/** Lazy routes. Menu entries come from core/navigation/workspaces.ts; keep both in step. */
export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login.page').then(m => m.LoginPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then(m => m.Shell),
    children: [
      { path: '', pathMatch: 'full', loadComponent: () => import('./features/home/home.page').then(m => m.HomePage) },
      {
        path: 'requests',
        canActivate: [permissionGuard('sample.read')],
        loadComponent: () => import('./features/sample/requests.page').then(m => m.RequestsPage)
      },
      {
        path: 'requests/new',
        canActivate: [permissionGuard('sample.write')],
        loadComponent: () => import('./features/sample/request-form.page').then(m => m.RequestFormPage)
      },
      {
        path: 'requests/:id',
        canActivate: [permissionGuard('sample.read')],
        loadComponent: () => import('./features/sample/request-details.page').then(m => m.RequestDetailsPage)
      },
      {
        path: 'requests/:id/edit',
        canActivate: [permissionGuard('sample.write')],
        loadComponent: () => import('./features/sample/request-form.page').then(m => m.RequestFormPage)
      },
      {
        path: 'dashboard',
        canActivate: [permissionGuard('sample.read')],
        loadComponent: () => import('./features/sample/charts.page').then(m => m.ChartsPage)
      },
      {
        path: 'assistant',
        canActivate: [permissionGuard('assistant.use')],
        loadComponent: () => import('./features/assistant/assistant.page').then(m => m.AssistantPage)
      },
      {
        path: 'admin/users',
        canActivate: [permissionGuard('platform.users.manage')],
        loadComponent: () => import('./features/admin/users.page').then(m => m.UsersPage)
      },
      { path: 'account', loadComponent: () => import('./features/account/account.page').then(m => m.AccountPage) }
    ]
  },
  { path: '**', redirectTo: '' }
];
