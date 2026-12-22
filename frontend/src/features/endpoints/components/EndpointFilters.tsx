import { Select } from '../../../components/ui/Select';
import { TextField } from '../../../components/ui/TextField';
import type { GroupDto } from '../../groups/api/groupsApi';
import styles from './EndpointFilters.module.css';

interface EndpointFiltersProps {
  search: string;
  status: string;
  group: string;
  groups: GroupDto[];
  onSearchChange: (value: string) => void;
  onStatusChange: (value: string) => void;
  onGroupChange: (value: string) => void;
}

export function EndpointFilters({
  search,
  status,
  group,
  groups,
  onSearchChange,
  onStatusChange,
  onGroupChange
}: EndpointFiltersProps) {
  return (
    <div className={styles.filters}>
      <TextField
        label="Buscar"
        type="search"
        placeholder="Nome ou URL"
        value={search}
        onChange={(event) => onSearchChange(event.target.value)}
      />
      <Select
        label="Status"
        value={status}
        onChange={(event) => onStatusChange(event.target.value)}
      >
        <option value="">Todos</option>
        <option value="true">Ativos</option>
        <option value="false">Inativos</option>
      </Select>
      <Select
        label="Grupo"
        value={group}
        onChange={(event) => onGroupChange(event.target.value)}
      >
        <option value="">Todos os grupos</option>
        <option value="ungrouped">Sem grupo</option>
        {groups.map((item) => (
          <option key={item.id} value={item.id}>
            {item.name}
          </option>
        ))}
      </Select>
    </div>
  );
}
