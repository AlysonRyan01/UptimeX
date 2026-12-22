import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createGroup,
  deleteGroup,
  groupKeys,
  listGroups,
  updateGroup,
  type CreateGroupInput,
  type GroupListParams,
  type UpdateGroupInput
} from '../api/groupsApi';
import { endpointKeys } from '../../endpoints/api/endpointsApi';

export function useGroups(params: GroupListParams = { page: 1, pageSize: 100 }) {
  return useQuery({
    queryKey: groupKeys.list(params),
    queryFn: ({ signal }) => listGroups(params, signal)
  });
}

export function useCreateGroup() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (input: CreateGroupInput) => createGroup(input),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: groupKeys.all });
    }
  });
}

export function useUpdateGroup() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, input }: { id: string; input: UpdateGroupInput }) =>
      updateGroup(id, input),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: groupKeys.all }),
        queryClient.invalidateQueries({ queryKey: endpointKeys.all })
      ]);
    }
  });
}

export function useDeleteGroup() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => deleteGroup(id),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: groupKeys.all }),
        queryClient.invalidateQueries({ queryKey: endpointKeys.all })
      ]);
    }
  });
}
