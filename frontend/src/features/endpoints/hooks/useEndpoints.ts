import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient
} from '@tanstack/react-query';
import {
  createEndpoint,
  deleteEndpoint,
  endpointKeys,
  getEndpoint,
  listEndpoints,
  setEndpointStatus,
  updateEndpoint,
  type CreateEndpointInput,
  type EndpointDto,
  type EndpointListParams,
  type UpdateEndpointInput
} from '../api/endpointsApi';
import { groupKeys } from '../../groups/api/groupsApi';

export function useEndpoints(params: EndpointListParams) {
  return useQuery({
    queryKey: endpointKeys.list(params),
    queryFn: ({ signal }) => listEndpoints(params, signal),
    placeholderData: keepPreviousData
  });
}

export function useEndpoint(id: string | undefined) {
  return useQuery({
    queryKey: endpointKeys.detail(id ?? ''),
    queryFn: ({ signal }) => getEndpoint(id!, signal),
    enabled: Boolean(id)
  });
}

export function useCreateEndpoint() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (input: CreateEndpointInput) => createEndpoint(input),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: endpointKeys.all }),
        queryClient.invalidateQueries({ queryKey: groupKeys.all })
      ]);
    }
  });
}

export function useUpdateEndpoint() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, input }: { id: string; input: UpdateEndpointInput }) =>
      updateEndpoint(id, input),
    onSuccess: async (updated: EndpointDto, variables) => {
      queryClient.setQueryData(endpointKeys.detail(variables.id), updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: endpointKeys.lists() }),
        queryClient.invalidateQueries({ queryKey: groupKeys.all })
      ]);
    }
  });
}

export function useSetEndpointStatus() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      setEndpointStatus(id, isActive),
    onSuccess: async (updated: EndpointDto, variables) => {
      queryClient.setQueryData(endpointKeys.detail(variables.id), updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: endpointKeys.lists() }),
        queryClient.invalidateQueries({ queryKey: groupKeys.all })
      ]);
    }
  });
}

export function useDeleteEndpoint() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => deleteEndpoint(id),
    onSuccess: async (_data, id) => {
      queryClient.removeQueries({ queryKey: endpointKeys.detail(id) });
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: endpointKeys.lists() }),
        queryClient.invalidateQueries({ queryKey: groupKeys.all })
      ]);
    }
  });
}
