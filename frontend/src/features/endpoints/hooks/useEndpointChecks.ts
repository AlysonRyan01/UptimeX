import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  endpointKeys,
  listChecks,
  runCheck,
  type CheckListParams
} from '../api/endpointsApi';
import { MANUAL_CHECK_REFRESH_MS, MONITORING_REFRESH_MS } from './useEndpoints';

export function useEndpointChecks(
  id: string | undefined,
  params: CheckListParams,
  fastRefresh = false
) {
  return useQuery({
    queryKey: endpointKeys.checkList(id ?? '', params),
    queryFn: ({ signal }) => listChecks(id!, params, signal),
    enabled: Boolean(id),
    placeholderData: keepPreviousData,
    refetchInterval: fastRefresh ? MANUAL_CHECK_REFRESH_MS : MONITORING_REFRESH_MS,
    refetchIntervalInBackground: false
  });
}

export function useRunCheck(id: string) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: () => runCheck(id),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: endpointKeys.checks(id) }),
        queryClient.invalidateQueries({ queryKey: endpointKeys.detail(id) })
      ]);
    }
  });
}
