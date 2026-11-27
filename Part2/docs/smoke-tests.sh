#!/usr/bin/env bash
# Смоук-тесты сервиса подписок через curl.
# Запуск: сначала запустить сервис (dotnet run в папке SubscriptionManager), потом:  bash smoke-tests.sh
# По умолчанию адрес http://localhost:5080, другой можно передать первым параметром.

BASE="${1:-http://localhost:5080}"
PASSED=0
FAILED=0

# call НОМЕР "описание" ОЖИДАЕМЫЙ_СТАТУС МЕТОД ПУТЬ [ТЕЛО_JSON] [ТОКЕН]
# Результат: тело ответа в $BODY, статус в $STATUS
call() {
  local num="$1" title="$2" expected="$3" method="$4" path="$5" data="$6" token="$7"
  local args=(-s -w $'\n%{http_code}' -X "$method" "$BASE$path")
  [ -n "$token" ] && args+=(-H "Authorization: Bearer $token")
  [ -n "$data" ] && args+=(-H "Content-Type: application/json" -d "$data")
  local out; out=$(curl "${args[@]}")
  STATUS="${out##*$'\n'}"
  BODY="${out%$'\n'*}"
  if [ "$STATUS" = "$expected" ]; then PASSED=$((PASSED+1)); mark="PASS"; else FAILED=$((FAILED+1)); mark="FAIL (ожидали $expected)"; fi
  echo "[$num] $title"
  echo "    $method $path -> $STATUS  $mark"
  [ -n "$BODY" ] && echo "    $BODY" | cut -c1-400
}
json_field() { echo "$BODY" | sed -E "s/.*\"$1\":\"?([^\",}]*)\"?.*/\1/"; }

echo "=== Служебное ==="
call 1 "Проверка работоспособности" 200 GET /health

echo; echo "=== Регистрация ==="
call 2 "Регистрация нового пользователя" 201 POST /api/auth/register '{"email":"anna@example.com","password":"Secret123"}'
call 3 "Повторная регистрация того же email" 409 POST /api/auth/register '{"email":"ANNA@example.com","password":"Secret123"}'
call 4 "Некорректный email" 400 POST /api/auth/register '{"email":"not-an-email","password":"Secret123"}'
call 5 "Короткий пароль" 400 POST /api/auth/register '{"email":"bob@example.com","password":"abc1"}'
call 6 "Пароль без цифр" 400 POST /api/auth/register '{"email":"bob@example.com","password":"onlyletters"}'
call 7 "Пустое тело запроса" 400 POST /api/auth/register '{}'

echo; echo "=== Вход ==="
call 8 "Неверный пароль" 401 POST /api/auth/login '{"email":"anna@example.com","password":"Wrong12345"}'
call 9 "Несуществующий email" 401 POST /api/auth/login '{"email":"nobody@example.com","password":"Secret123"}'
call 10 "Успешный вход" 200 POST /api/auth/login '{"email":"anna@example.com","password":"Secret123"}'
TOKEN=$(json_field token)

echo; echo "=== Контроль доступа ==="
call 11 "Список подписок без токена" 401 GET /api/subscriptions
call 12 "Список подписок с неверным токеном" 401 GET /api/subscriptions "" "bad-token"

echo; echo "=== Подписки: создание ==="
call 13 "Netflix, ежемесячно" 201 POST /api/subscriptions '{"name":"Netflix","price":999,"period":"Month","startDate":"2026-10-01","comment":"семейный тариф"}' "$TOKEN"
NETFLIX=$(json_field id)
call 14 "Яндекс Плюс, старт 31 января (проверка конца месяца)" 201 POST /api/subscriptions '{"name":"Яндекс Плюс","price":299,"period":"Month","startDate":"2026-01-31"}' "$TOKEN"
YANDEX=$(json_field id)
call 15 "Тренажёрка, еженедельно" 201 POST /api/subscriptions '{"name":"Зал","price":500,"period":"Week","startDate":"2026-11-02"}' "$TOKEN"
call 16 "Adobe, ежегодно" 201 POST /api/subscriptions '{"name":"Adobe","price":5000,"period":"Year","startDate":"2025-11-25"}' "$TOKEN"
call 17 "Отрицательная цена и нет названия" 400 POST /api/subscriptions '{"price":-5,"period":"Month","startDate":"2026-10-01"}' "$TOKEN"
call 18 "Неизвестный период" 400 POST /api/subscriptions '{"name":"X","price":10,"period":"Decade","startDate":"2026-10-01"}' "$TOKEN"
call 19 "Неверная дата" 400 POST /api/subscriptions '{"name":"X","price":10,"period":"Month","startDate":"31-31-2026"}' "$TOKEN"

echo; echo "=== Подписки: чтение и изменение ==="
call 20 "Список всех подписок" 200 GET /api/subscriptions "" "$TOKEN"
call 21 "Список только активных" 200 GET "/api/subscriptions?status=Active" "" "$TOKEN"
call 22 "Фильтр с неверным статусом" 400 GET "/api/subscriptions?status=Foo" "" "$TOKEN"
call 23 "Одна подписка по id" 200 GET "/api/subscriptions/$NETFLIX" "" "$TOKEN"
call 24 "Несуществующий id" 404 GET "/api/subscriptions/00000000-0000-0000-0000-000000000000" "" "$TOKEN"
call 25 "Изменение цены Netflix" 200 PUT "/api/subscriptions/$NETFLIX" '{"name":"Netflix","price":1199,"period":"Month","startDate":"2026-10-01"}' "$TOKEN"
call 26 "Изменение с неверными данными" 400 PUT "/api/subscriptions/$NETFLIX" '{"name":"Netflix","price":0,"period":"Month","startDate":"2026-10-01"}' "$TOKEN"

echo; echo "=== Статусы ==="
call 27 "Приостановить Яндекс Плюс (следующего списания нет)" 200 PATCH "/api/subscriptions/$YANDEX/status" '{"status":"Paused"}' "$TOKEN"
call 28 "Возобновить Яндекс Плюс" 200 PATCH "/api/subscriptions/$YANDEX/status" '{"status":"Active"}' "$TOKEN"
call 29 "Неверный статус" 400 PATCH "/api/subscriptions/$YANDEX/status" '{"status":"Dead"}' "$TOKEN"

echo; echo "=== Аналитика ==="
call 30 "Расходы за 2026 год" 200 GET "/api/analytics/expenses?from=2026-01-01&to=2026-12-31" "" "$TOKEN"
call 31 "Расходы только за октябрь" 200 GET "/api/analytics/expenses?from=2026-10-01&to=2026-10-31" "" "$TOKEN"
call 32 "Период задан наоборот" 400 GET "/api/analytics/expenses?from=2026-12-31&to=2026-01-01" "" "$TOKEN"
call 33 "Не указан параметр to" 400 GET "/api/analytics/expenses?from=2026-01-01" "" "$TOKEN"
call 34 "Прогноз на 30 дней" 200 GET /api/analytics/forecast "" "$TOKEN"

echo; echo "=== Отмена подписки ==="
call 35 "Отменить Netflix" 200 PATCH "/api/subscriptions/$NETFLIX/status" '{"status":"Cancelled"}' "$TOKEN"
call 36 "Возобновить отменённую (нельзя)" 400 PATCH "/api/subscriptions/$NETFLIX/status" '{"status":"Active"}' "$TOKEN"
call 37 "Редактировать отменённую (нельзя)" 400 PUT "/api/subscriptions/$NETFLIX" '{"name":"Netflix","price":1,"period":"Month","startDate":"2026-10-01"}' "$TOKEN"

echo; echo "=== Чужие данные ==="
call 38 "Регистрация второго пользователя" 201 POST /api/auth/register '{"email":"boris@example.com","password":"Password99"}'
call 39 "Вход второго пользователя" 200 POST /api/auth/login '{"email":"boris@example.com","password":"Password99"}'
TOKEN2=$(json_field token)
call 40 "Второй пользователь видит пустой список" 200 GET /api/subscriptions "" "$TOKEN2"
call 41 "Чужая подписка: чтение" 404 GET "/api/subscriptions/$YANDEX" "" "$TOKEN2"
call 42 "Чужая подписка: изменение" 404 PUT "/api/subscriptions/$YANDEX" '{"name":"Взлом","price":1,"period":"Month","startDate":"2026-10-01"}' "$TOKEN2"
call 43 "Чужая подписка: удаление" 404 DELETE "/api/subscriptions/$YANDEX" "" "$TOKEN2"
call 44 "Чужая подписка: смена статуса" 404 PATCH "/api/subscriptions/$YANDEX/status" '{"status":"Cancelled"}' "$TOKEN2"
call 45 "Аналитика второго пользователя пуста" 200 GET "/api/analytics/expenses?from=2026-01-01&to=2026-12-31" "" "$TOKEN2"

echo; echo "=== Удаление и выход ==="
call 46 "Удаление подписки" 204 DELETE "/api/subscriptions/$NETFLIX" "" "$TOKEN"
call 47 "Повторное удаление" 404 DELETE "/api/subscriptions/$NETFLIX" "" "$TOKEN"
call 48 "Выход" 204 POST /api/auth/logout "" "$TOKEN"
call 49 "Старый токен больше не работает" 401 GET /api/subscriptions "" "$TOKEN"

echo
echo "ИТОГО: пройдено $PASSED, не пройдено $FAILED"
[ "$FAILED" -eq 0 ]
