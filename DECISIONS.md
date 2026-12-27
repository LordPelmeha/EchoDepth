# Решения (отступления от GDD / плана)

## 2026-12-27 — Независимая подсветка врагов

По согласованию с лидом яркость врага определяется попаданием чужих волн и затухает с момента попадания. Собственные волны больше не усиливают уже открытого врага. Причина — устранение мерцания из-за двух независимых проверок видимости и смены глобальных волн шейдера.

## 2026-11-29 — K4: ссылка AggressionSettings перенесена с ListenerSettings на EnemyAggression

- **Что:** В `BEAM_TASKS_round1.md` таблица предполагала ссылку `Aggression` (AggressionSettings) внутри `ListenerSettings`. В K4 ссылка назначается напрямую на компонент `EnemyAggression` (`[SerializeField] private AggressionSettings _aggressionSettings`), как `PhysicsLayers` на `EnemyBase`. В `ListenerSettings` поля агрессии нет.
- **Почему:** единый паттерн с `PhysicsLayers` на компоненте; меньше связей между SO; агрессия — свойство компонента `EnemyAggression`, а не listener-настроек. Отклонение зафиксировано в плане K4 (раздел 5).

## 2026-11-29 — K4: значения AggressiveMultiplier / ArrivalDistance / PostStunTargetUpdateDistance / MoveRayLength / AvoidanceAngle

- **Что:** Поля `AggressiveMultiplier` (0.7), `ArrivalDistance` (0.2), `PostStunTargetUpdateDistance` (0.5), `MoveRayLength` (1), `AvoidanceAngle` (45) перенесены в SO как есть из кода. Значения подтверждены инспектором для полей, которые там существовали (`DecayRate`, `SlowThreshold`, `FastThreshold`, `InterestMax`, `BlockByWalls`, `PatrolSpeed`, `SlowChaseSpeed`, `FastChaseSpeed`, `StunRestDuration`, `StunAwakeningDuration`, `StunRecoveryDuration`, `PostStunDuration`, `PostStunSpeedMultiplier`, `StuckDistance`, `StuckTime`, `WaitTimeMin`, `WaitTimeMax`); для перечисленных выше — кодовые, лид заполнит ассеты этими значениями.
- **Почему:** K4 требует убрать числовые литералы; значения взяты из кода (совпадают с фактическим поведением). Лид может скорректировать в ассетах.

## 2026-12-01 — Listener echo waves: only Listener emits (EchoLocator untouched)
- **Что:** Эхо-волны врага испускает только Слухач (ListenerAI) по пройденной дистанции; Эхолокатор не трогаем.
- **Почему:** задача спринта ограничена Слухачом; другие враги — отдельные задачи.

## 2026-12-01 — Listener echo waves: red color (deviation from b/w style)
- **Что:** Волны Слухача красные (альфа 1), игроковские волны сохраняют цвет материала (альфа-сентинел 0).
- **Почему:** визуальное различение владельца волны; отклонение от ч/б стиля зафиксировано.

## 2026-12-01 — Listener echo waves: emission by distance
- **Что:** Волна испускается каждые StepDistance единиц пути, пока Слухач движется; значения по состояниям (Patrolling 2/4/0.5, ChasingSlow 1.5/5/0.7, ChasingFast 1/6/1.0, Returning 2/4/0.5). Скорость распространения — глобальная из EchoSettings.
- **Почему:** предсказуемая эмиссия, единый визуальный ритм.

## 2026-11-29 — K4: _patrolRadius кодовый дефолт выровнен до 4

- **Что:** `PatrolArea._patrolRadius` кодовый дефолт изменён с 5 на 4 (совпадает с инспектором SampleScene).
- **Почему:** устранить расхождение код/сцена, отмеченное в плане K4 (раздел 3/11). Поле остаётся на компоненте (размещение).

## 2026-12-27 — Контактный урон и роль Эхолокатора

По решению лида игрок имеет 2 HP и секунду защиты от всех врагов после удара. Это даёт шанс выйти из двойного контакта. Импульс Эхолокатора обнаруживает движение в момент встречи с фронтом. Эхолокатор медленно проверяет последнюю позицию и учащает щелчки. Быстрая погоня остаётся у Слухача.
