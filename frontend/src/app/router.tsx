import { Route, Routes } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { PublicOnly, RequireAuth } from '../features/auth/RequireAuth';
import { DashboardPage } from '../features/dashboard/pages/DashboardPage';
import { LoginPage } from '../features/auth/pages/LoginPage';
import { ForgotPasswordPage } from '../features/auth/pages/ForgotPasswordPage';
import { RegisterPage } from '../features/auth/pages/RegisterPage';
import { ResetPasswordPage } from '../features/auth/pages/ResetPasswordPage';
import { EndpointDetailsPage } from '../features/endpoints/pages/EndpointDetailsPage';
import { EndpointEditPage } from '../features/endpoints/pages/EndpointEditPage';
import { EndpointFormPage } from '../features/endpoints/pages/EndpointFormPage';
import { EndpointListPage } from '../features/endpoints/pages/EndpointListPage';
import { GroupsPage } from '../features/groups/pages/GroupsPage';
import { IncidentListPage } from '../features/incidents/pages/IncidentListPage';
import { NotificationPreferencesPage } from '../features/notifications/pages/NotificationPreferencesPage';

export function AppRoutes() {
  return (
    <Routes>
      <Route element={<PublicOnly />}>
        <Route path="/entrar" element={<LoginPage />} />
        <Route path="/cadastro" element={<RegisterPage />} />
      </Route>
      <Route path="/recuperar-senha" element={<ForgotPasswordPage />} />
      <Route path="/redefinir-senha" element={<ResetPasswordPage />} />
      <Route element={<RequireAuth />}>
        <Route path="/" element={<DashboardPage />} />
        <Route path="/endpoints" element={<EndpointListPage />} />
        <Route path="/endpoints/new" element={<EndpointFormPage />} />
        <Route path="/endpoints/:id" element={<EndpointDetailsPage />} />
        <Route path="/endpoints/:id/edit" element={<EndpointEditPage />} />
        <Route path="/groups" element={<GroupsPage />} />
        <Route path="/incidents" element={<IncidentListPage />} />
        <Route path="/notifications" element={<NotificationPreferencesPage />} />
      </Route>
      <Route
        path="*"
        element={
          <div>
            <EmptyState
              title="Página não encontrada"
              description="O endereço acessado não existe no UptimeX."
            />
          </div>
        }
      />
    </Routes>
  );
}
