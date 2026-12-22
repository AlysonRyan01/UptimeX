import { Select } from '../../../components/ui/Select';
import { TextField } from '../../../components/ui/TextField';
import type { GroupDto } from '../../groups/api/groupsApi';
import styles from './EndpointFilters.module.css';

interface EndpointFiltersProps {
  search: string;
  status: string;
  group: string;
  state: string;
  groups: GroupDto[];
  onSearchChange: (value: string) => void;
  onStatusChange: (value: string) => void;
  onGroupChange: (value: string) => void;
  onStateChange: (value: string) => void;
}

export function EndpointFilters({
  search,
  status,
  group,
  state,
  groups,
  onSearchChange,
  onStatusChange,
  onGroupChange,
  onStateChange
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
        label="Estado"
        value={state}
        onChange={(event) => onStateChange(event.target.value)}
      >
        <option value="">Todos os estados</option>
        <option value="Online">Online</option>
        <option value="Offline">Offline</option>
        <option value="Waiting">Aguardando</option>
        <option value="Paused">Pausado</option>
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
