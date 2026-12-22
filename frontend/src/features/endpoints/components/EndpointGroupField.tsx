import { Select } from '../../../components/ui/Select';
import { useGroups } from '../../groups/hooks/useGroups';

interface EndpointGroupFieldProps {
  value: string;
  onChange: (value: string) => void;
  error?: string;
  disabled?: boolean;
}

export function EndpointGroupField({
  value,
  onChange,
  error,
  disabled
}: EndpointGroupFieldProps) {
  const groupsQuery = useGroups();
  const groups = groupsQuery.data?.items ?? [];

  return (
    <Select
      label="Grupo"
      value={value}
      onChange={(event) => onChange(event.target.value)}
      error={error}
      disabled={disabled || groupsQuery.isPending}
    >
      <option value="">Sem grupo</option>
      {groups.map((group) => (
        <option key={group.id} value={group.id}>
          {group.name}
        </option>
      ))}
    </Select>
  );
}
