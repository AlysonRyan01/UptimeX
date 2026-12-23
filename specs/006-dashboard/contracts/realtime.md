# Contrato de tempo real

- **Endereço**: `/hubs/dashboard` (SignalR, WebSocket, sem negociação).
- **Autenticação**: JWT em `?access_token=`. Sem sessão válida a conexão é recusada.
- **Grupo**: definido pelo servidor a partir do claim `tenant_id`. O hub não expõe métodos ao cliente.
- **Servidor → cliente**: `dashboardChanged`, sem argumentos.
- **Cliente**: ao receber, e ao (re)conectar, consulta `GET /api/v1/dashboard`.
- **Encerramento pelo servidor**: token expirado, logout, sessão revogada ou expirada (até 5 s).
