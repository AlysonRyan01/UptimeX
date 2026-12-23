import type { ComponentType } from 'react';
import {
  DashboardIcon,
  EndpointsIcon,
  GroupsIcon,
  IncidentsIcon,
  NotificationsIcon
} from '../components/ui/Icons';

export const NAVIGATION: { to: string; label: string; Icon: ComponentType }[] = [
  { to: '/', label: 'Dashboard', Icon: DashboardIcon },
  { to: '/endpoints', label: 'Endpoints', Icon: EndpointsIcon },
  { to: '/groups', label: 'Grupos', Icon: GroupsIcon },
  { to: '/incidents', label: 'Incidentes', Icon: IncidentsIcon },
  { to: '/notifications', label: 'Notificações', Icon: NotificationsIcon }
];
