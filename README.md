# MedicalApi — домашнее задание по аутентификации и авторизации

Учебный API клиники на ASP.NET Core и PostgreSQL. В нём есть карточки пациентов, справки, каталог видов справок, записи на приём и учебный госреестр. Права каждого маршрута описаны в [roles.md](roles.md). Разбор трёх ошибок и сценарий защиты работы находятся в [homework.md](homework.md).

## Запуск на Windows

Нужны .NET 10 SDK и PostgreSQL. В PowerShell из папки проекта задайте подключение к учебной базе и случайный ключ JWT.

```powershell
$env:ConnectionStrings__MedicalDb = 'Host=localhost;Database=medical_api;Username=postgres;Password=ВАШ_ПАРОЛЬ_POSTGRES'
$env:Jwt__Key = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet restore
dotnet run --no-launch-profile -- --migrate
```

Используйте один и тот же ключ в рамках демонстрации. Для следующих сеансов можно хранить настройки через `dotnet user-secrets`. Для локальной проверки запустите `dotnet run --launch-profile http` и откройте [Swagger](http://localhost:5046/swagger). В диалоге **Authorize** вставляйте только значение поля `token`.

### Первый главврач

Создайте начальный профиль в той же учебной базе. Команда читает значения из окружения.

```powershell
$env:Bootstrap__Login = 'chief_admin'
$secret = Read-Host 'Введите новый пароль главврача' -AsSecureString
$env:Bootstrap__Password = [System.Net.NetworkCredential]::new('', $secret).Password
dotnet run --no-launch-profile -- --bootstrap-account
Remove-Item Env:Bootstrap__Password
```

В Query Tool приложения pgAdmin для этой базы выполните запрос один раз:

```sql
UPDATE "Accounts"
SET "Role" = 'ChiefDoctor'
WHERE "Login" = 'chief_admin' AND "Role" = 'Patient' AND "PatientId" IS NULL;
```

Сотрудников создаёт главврач через `POST /api/accounts/staff`. Роли меняются через `PUT /api/accounts/{id}/role`.

### Пациент

1. Регистратор или главврач создаёт карточку через `POST /api/patients`. Запрос принимает `pin` и необязательные поля `phone`, `email`, `bloodType`. ФИО и дата рождения приходят из учебного госреестра. Два тестовых ПИН — `21203199850123` и `12507200350456`.
2. После проверки личности регистратор выдаёт одноразовый код через `POST /api/patients/{id}/activation-code`. В базе хранится хеш кода, срок действия — 15 минут.
3. Пациент передаёт `login`, `password`, `pin` и `activationCode` в `POST /api/auth/register`, затем входит через `POST /api/auth/login`. В JWT выдаются `sub`, `role` и, для привязанной учётной записи пациента, `patientId`.
4. Своя карточка и справки доступны по `GET /api/me` и `GET /api/me/spravki`.

### Правила входа

- Логин из 3–32 латинских букв, цифр или подчёркиваний, начинается с буквы. Регистр приводится к нижнему. `aibek` и `Aibek` занимают один логин.
- Пароль содержит 12–128 символов, минимум одну букву и одну цифру. Сервер отклоняет некоторые распространённые комбинации и пароль с логином. ASP.NET Core хранит хеш с солью.
- Пять неудачных попыток блокируют вход на пять минут. При включённой 2FA отсутствие или ошибочный код тоже считаются попыткой.
- Для 2FA вызовите `POST /api/auth/2fa/setup` с паролем и внесите полученный секрет в приложение-аутентификатор как ключ с проверкой по времени. Отправьте шестизначный `code` в `POST /api/auth/2fa/confirm`. После подтверждения войдите заново с паролем и кодом следующего интервала. **Храните ключи ASP.NET Core Data Protection вместе с учебной установкой**, чтобы приложение могло читать зашифрованные секреты после перезапуска.
- Дополнительная функция — блокировка сотрудника главврачом. После блокировки даже ранее выданный JWT теряет доступ. При снятии блокировки сотрудник входит заново.
