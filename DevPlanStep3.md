### 🔊 Шаг 3: Волновые фронты (многоволновая эхо-система + звук игрока)
---

## 🎯 Цель шага
Переработать эхолокацию так, чтобы:
1. Поддерживалось **несколько волновых фронтов одновременно** (шаг + бег + щелчок могут сосуществовать). Жёсткий потолок — 16 фронтов (размер шейдерных массивов `_WaveCenters[32]`, `_WaveRadii[16]`, `_WaveEnergies[16]`).
2. Убрана подсветка контуров объектов; остаётся только **подсветка внутри объектов**.
3. Волна просвечивает объект столько, насколько хватает энергии; объекты за другим объектом не освещаются (окклюзия).
4. Добавлена **звуковая система игрока**: шаги, бег, щелчок — каждый со своим клипом, радиусом, интервалом и громкостью. Каждый звук порождает эхо-фронт с соответствующим `MaxRadius`.

---

## 🧩 Ключевые концепции

### 1. WaveFront (Волновой фронт)
Поля:
- `Origin` — точка старта волны (позиция игрока).
- `Radius` — текущий радиус расширения.
- `Speed` — скорость расширения (общая `_EchoSpeed`).
- `Energy` — текущая сила эха (`1.0` = полная, `0` = исчезла). `Energy = Clamp01(1 - Age / LifeTime)`, `LifeTime = MaxRadius / _EchoSpeed`.
- `Age` — время жизни.
- `MaxRadius` — максимальный радиус, задаётся отдельно для каждого типа звука (шаг 2.0, бег 3.5, щелчок 9.0).

Удалены: `InitialSpeed`, `InitialEnergy`, `Generation`, `SourceCollider`, `ReflectedColliders`.

### 2. EchoSystem
- `_MaxFronts` и `_FadeDuration` удалены.
- `TriggerEcho(float maxRadius)` создаёт фронт с переданным `MaxRadius`; проверки `_fronts.Count == 0` нет — множественные фронты допустимы.
- `Update()`: `Radius += _EchoSpeed * dt`, `LifeTime = MaxRadius / _EchoSpeed`, `Energy = Clamp01(1 - Age / LifeTime)`, каулл при `Energy <= 0`.
- LineRenderer: активируется `min(fronts.Count, segments.Count)` сегментов, по одному кольцу на фронт, альфа/толщина ~ `Energy`.
- Shader-глобалы: `_WaveCount`, `_WaveCenters[32]`, `_WaveRadii[16]`, `_WaveEnergies[16]`, `_OccluderCount`/`_OccluderData` (окклюзия через AABB объектов с шейдером EchoReveal).

### 3. Звук игрока (PlayerSoundSystem)
Размещается на Player. Требует `AudioSource` (добавляется автоматически через `[RequireComponent]`).
Настройки по типу звука (`[SerializeField]`):

| Звук | MaxRadius | Интервал | Громкость | Триггер |
|------|-----------|----------|-----------|---------|
| Шаг | 2.0 | 0.45 сек | 0.3 | автоматически при движении |
| Бег | 3.5 | 0.25 сек | 0.6 | автоматически при беге |
| Щелчок | 9.0 | — | 1.0 | по нажатию Echo |

Шаги отслеживаются таймером на базе `Time.time` (не `InvokeRepeating`). При движении с удержанием Sprint звучит "бег" с коротким интервалом и большим радиусом. Щелчок (Echo) играет отдельный звук и создаёт крупный фронт.

### 4. PlayerMovement (Sprint)
Действие `Sprint` (`<Keyboard>/leftShift`, `<Gamepad>/leftStickPress`, `<XRController>/trigger`) подключено к коду: при удержании скорость движения умножается на `sprintMultiplier` (`[SerializeField]`). Архитектура движения (`Rigidbody2D.linearVelocity` в `FixedUpdate`) не меняется.

### 5. EchoInputReceiver
Функционал Echo перешёл в `PlayerSoundSystem`. Компонент `EchoInputReceiver` убран с Player, чтобы избежать двойного триггера Echo.

---

## 🔗 Как системы связаны

```
[Player] --Move/Sprint/Echo (PlayerInput)--> [PlayerSoundSystem]
                                                |
                                                ├──> AudioSource.PlayOneShot (шаг/бег/щелчок)
                                                |
                                                └──> [EchoSystem.TriggerEcho(maxRadius)]
                                                           |
                                                           ├──> [List<WaveFront>]  (до 16 фронтов)
                                                           |      — обновление каждый кадр (радиус, энергия, каулл)
                                                           |
                                                           ├──> [LineRenderer-кольца]  — по одному на активный фронт
                                                           |
                                                           └──> [Shader globals]
                                                                  _WaveCount, _WaveCenters[16], _WaveRadii[16], _WaveEnergies[16]
                                                                  _OccluderCount, _OccluderData[256]
                                                                  _EditMode
```

---

## 📋 Поэтапный план

1. `WaveFront.cs`: убрать `InitialSpeed`, `InitialEnergy`; добавить `MaxRadius`.
2. `EchoSystem.cs`: убрать `_MaxFronts`, `_FadeDuration`; `TriggerEcho(float maxRadius)` без проверки `== 0`; `Update()` — затухание по `LifeTime = MaxRadius / _EchoSpeed`, каулл при `Energy <= 0`; LineRenderer-кольцо на каждый фронт; шейдер-глобалы для до 16 фронтов.
3. `PlayerSoundSystem.cs` (создать): на Player; `[SerializeField]` клипы/MaxRadius/интервал/громкость для шага/бега/щелчка; `AudioSource`; ссылка на `EchoSystem`; callback'и `OnMove`/`OnSprint`/`OnEcho`; шаги по таймеру `Time.time`; каждый звук вызывает `TriggerEcho(соответствующий MaxRadius)`.
4. `PlayerMovement.cs`: обработка ввода `Sprint` — множитель скорости `sprintMultiplier`.
5. `EchoInputReceiver.cs`: убрать обработку Echo / убрать компонент с Player.
6. Обновить `PROJECT_PLAN.md` (§3) и `DevPlanStep3.md` под многоволновую схему + звук игрока.
7. Валидация (Play Mode): хождение → шаги + мелкие волны (2.0); бег → более крупные волны (3.5); Space → щелчок + крупная волна (9.0); одновременно `_fronts.Count > 1`; каждая волна затухает плавно до 0 за своё `LifeTime`; консоль без ошибок.

---

## ✅ Критерии приёмки

- При движении раздаются шаги и создаются маленькие волны (MaxRadius 2.0).
- При беге (Sprint) раздаётся звук бега и создаются волны радиуса 3.5.
- По нажатию Echo (Space) раздаётся щелчок и создаётся крупная волна (MaxRadius 9.0).
- Несколько фронтов отображаются одновременно (`_fronts.Count > 1`), без переполнения шейдерных массивов (макс 16).
- Каждая волна плавно затухает и исчезает по истечении своего `LifeTime`.
- Sprint ускоряет движение и переключает шаги на звук бега.
- Ошибок компиляции и runtime-исключений нет.
