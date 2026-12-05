# Права доступа MedicalApi

| Метод и адрес | Без входа | Пациент | Регистратор | Врач | Главврач |
| --- | --- | --- | --- | --- | --- |
| `POST /api/auth/register` | Да | Да | Да | Да | Да |
| `POST /api/auth/login` | Да | Да | Да | Да | Да |
| `POST /api/auth/2fa/setup` | — | Да | Да | Да | Да |
| `POST /api/auth/2fa/confirm` | — | Да | Да | Да | Да |
| `GET /api/patients` | — | — | Да | Да | Да |
| `GET /api/patients/{id}` | — | Своя | Да | Да | Да |
| `GET /api/patients/{id}/spravki` | — | Свои | — | Да | Да |
| `POST /api/patients` | — | — | Да | — | Да |
| `PUT /api/patients/{id}` | — | — | Да | — | Да |
| `DELETE /api/patients/{id}` | — | — | — | — | Да |
| `POST /api/patients/{id}/activation-code` | — | — | Да | — | Да |
| `GET /api/me` | — | Своя | — | — | — |
| `GET /api/me/spravki` | — | Свои | — | — | — |
| `GET /api/spravki` | — | Свои | — | Да | Да |
| `GET /api/spravki/{id}` | — | Своя | — | Да | Да |
| `POST /api/spravki` | — | — | — | Да | Да |
| `PUT /api/spravki/{id}` | — | — | — | Да | Да |
| `DELETE /api/spravki/{id}` | — | — | — | — | Да |
| `GET /api/spravkatypes` | — | — | Да | Да | Да |
| `GET /api/spravkatypes/{id}` | — | — | Да | Да | Да |
| `POST /api/spravkatypes` | — | — | — | — | Да |
| `PUT /api/spravkatypes/{id}` | — | — | — | — | Да |
| `DELETE /api/spravkatypes/{id}` | — | — | — | — | Да |
| `GET /api/appointments` | — | Свои | Да | Да | Да |
| `GET /api/appointments/{id}` | — | Своя | Да | Да | Да |
| `POST /api/appointments` | — | — | Да | — | Да |
| `PUT /api/appointments/{id}` | — | — | Да | — | Да |
| `DELETE /api/appointments/{id}` | — | — | — | — | Да |
| `GET /api/gosreestr/{pin}` | — | — | Да | — | Да |
| `GET /api/accounts` | — | — | — | — | Да |
| `POST /api/accounts/staff` | — | — | — | — | Да |
| `PUT /api/accounts/{id}/role` | — | — | — | — | Да |
| `PUT /api/accounts/{id}/disabled` | — | — | — | — | Да |
| `GET /swagger`, `GET /swagger/v1/swagger.json` | Да | Да | Да | Да | Да |

Без действующей сессии закрытый маршрут отвечает **401**. Если сессия действующая, а роль или владелец не подходят, сервер отвечает **403**. В фильтрах справок и записей на приём пациент может указать только свой `patientId`. Без фильтра сервер подставляет идентификатор из JWT.

Регистратор оформляет карточки и приёмы. Врач читает карточки и выписывает справки. Главврач управляет сотрудниками, каталогом и удалением. Главврач не может снять роль с себя или заблокировать собственную учётную запись. Одновременные изменения полномочий проверяются в транзакциях PostgreSQL.
