import { Navigate, Route, Routes } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { EndpointDetailsPage } from '../features/endpoints/pages/EndpointDetailsPage';
import { EndpointEditPage } from '../features/endpoints/pages/EndpointEditPage';
import { EndpointFormPage } from '../features/endpoints/pages/EndpointFormPage';
import { EndpointListPage } from '../features/endpoints/pages/EndpointListPage';
import { GroupsPage } from '../features/groups/pages/GroupsPage';

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/endpoints" replace />} />
      <Route path="/endpoints" element={<EndpointListPage />} />
      <Route path="/endpoints/new" element={<EndpointFormPage />} />
      <Route path="/endpoints/:id" element={<EndpointDetailsPage />} />
      <Route path="/endpoints/:id/edit" element={<EndpointEditPage />} />
      <Route path="/groups" element={<GroupsPage />} />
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
