import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { dashboardApi, type DashboardPeriod } from '../api/dashboardApi';

export const dashboardKeys = {
  all: ['dashboard'] as const,
  period: (period: DashboardPeriod) => ['dashboard', period] as const
};

export function useDashboard(period: DashboardPeriod, refetchInterval: number) {
  return useQuery({
    queryKey: dashboardKeys.period(period),
    queryFn: ({ signal }) => dashboardApi.get(period, signal),
    placeholderData: keepPreviousData,
    refetchInterval
  });
}
