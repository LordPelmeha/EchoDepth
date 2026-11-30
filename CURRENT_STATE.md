# Текущее состояние проекта «Эхо во тьме» (Echo in the Dark)

> Документ описывает фактическое состояние кодовой базы и игры на момент анализа (ветка `enemy`, коммит `ffec5af`, с незакоммиченными правками в рабочей копии).  
> Движок: **Unity 6000.3.14f1** (Unity 6), **URP 17.3.0** (2D Renderer), Cinemachine 3.1.7, Input System 1.19.0.

---

## 1. Общая информация

- **Название:** Echo in the Dark / «Эхо во тьме».
- **Жанр (по GDD):** тактический стелс-рогалик в темноте, где «зрение» даёт звук (эхолокация).
- **Платформа:** PC (клавиатура + мышь), Unity 2D top-down.
- **Репозиторий:** локальный git, ветка `enemy` (от `main`), удалённый `origin/enemy`.
- **Текущий этап:** прототип ядра. Реализованы эхолокация (многоволновая), звук игрока, базовый враг «Слухач» (ListenerAI) с агрессией, патрулированием, оглушением тазером. Процедурная генерация, инвентарь, мета-прогрессия, лагерь, другие враги — не реализованы.
- **Тестовая сцена:** `Assets/Scenes/SampleScene.unity` (единственная сцена в Build Settings).

---

## 2. Структура проекта

```
E:\Echo Depth
├── Assets
│   ├── AB/                     # Плагин AnkleBreaker MCP for Unity (редакторский, не игра)
│   ├── Materials/              # Материалы (EchoWave, EchoMask, стены, пол, враг, лут, игрок)
│   ├── Prefabs/                # Player.prefab
│   ├── Scenes/                 # SampleScene.unity
│   ├── Scripts/
│   │   ├── Audio/              # Эхо-система и звук
│   │   ├── Enemy/              # Враги и AI
│   │   ├── Interfaces/         # IStunnable
│   │   └── Player/             # Игрок, движение, звук, тазер
│   ├── Shaders/                # EchoReveal.shader
│   ├── Settings/               # URP 2D renderer, профили
│   └── Sprites/                # WhiteSquare
├── Packages/                   # manifest.json (Unity-пакеты)
├── ProjectSettings/            # Настройки проекта, TagManager (слои)
├── DevPlan.md                  # План шага 1
├── DevPlanStep3.md             # План шага 3 (многоволновое эхо + звук игрока)
├── DisDoc.md                   # Game Design Document
├── PROJECT_PLAN.md             # Годовой план разработки
├── Plan_2Weeks.md              # 2-недельный план
└── README.md
```

Ключевые документы: `DisDoc.md` (GDD), `PROJECT_PLAN.md` (roadmap), `DevPlan.md`, `DevPlanStep3.md`, `Plan_2Weeks.md`.

---

## 3. Архитектура

### 3.1. Общие принципы

- **Компонентная архитектура Unity**: логика разбита на MonoBehaviour-компоненты, навешанные на GameObject'ы сцены.
- **Синглтоны**: `EchoSystem.Instance`, `SoundManager.Instance` — глобальные точки доступа.
- **Событийная модель звука**: `SoundManager.EmitSound(...)` создаёт `SoundEvent`, рассылает его всем `ISoundListener` в радиусе, и при необходимости запускает эхо-волну через `EchoSystem`.
- **Визуализация эха — шейдерная**: `EchoReveal.shader` (URP 2D) читает глобальные массивы Unity (`_WaveCenters`, `_WaveRadii`, `_WaveEnergies`, `_OccluderData`) и подсвечивает контуры объектов, у которых материал использует этот шейдер.
- **AI врага**: двухслойная — `EnemyAggression` (интерес/агрессия, реакция на эхо-волны) + `ListenerAI` (машина состояний движения: патруль/преследование/возврат/оглушение).

### 3.2. Поток данных (эхо)

```
Ввод игрока (WASD / Sprint / Space / ЛКМ)
  → PlayerMovement (Rigidbody2D.linearVelocity)
  → PlayerSoundSystem (шаги/бег по дистанции, щелчок по OnEcho)
     → AudioSource.PlayOneShot(клип)
     → SoundManager.EmitSound(pos, radius, loudness, type, source, clip, volume, createEchoWave)
        → (если createEchoWave) EchoSystem.TriggerEcho(maxRadius)
        → Physics2D.OverlapCircleNonAlloc → ISoundListener.OnSoundHeard(evt)
        → registered listeners fallback (дистанция)
  → EchoSystem.Update()
     → обновление WaveFront (Radius += speed*dt, Energy = Clamp01(1-Age/LifeTime))
     → сбор окклюдеров (Collider2D со SpriteRenderer, материал EchoReveal, без EnemyBase/ListenerAI)
     → отрисовка колец LineRenderer (до 96 сегментов, 64 точки)
     → запись глобалей шейдера (_WaveCount, _WaveCenters[32], _WaveRadii[16], _WaveEnergies[16], _OccluderCount, _OccluderData[256])
  → EchoReveal.shader (на материалах стен/пола/врага/лута) подсвечивает пиксели внутри волн, с учётом окклюзии AABB
```

### 3.3. Поток данных (враг Listener)

```
SoundManager.EmitSound → EnemyHearing.OnSoundHeard (если в радиусе слуха и чувствительность > 0)
  → ListenerAI.OnSoundHeard (через EnemyAI? нет: ListenerAI не использует EnemyAI; агрессия отдельно)
```

Примечание: `ListenerAI` не наследует `EnemyAI` и не реализует `ISoundListener` напрямую. Реакция на звук идёт через `EnemyAggression`, которая отслеживает `EchoSystem.GetActiveWaves()` (волны эха), а не `SoundEvent`. То есть Listener реагирует на эхо-волны, а не на дискретные звуки. `EnemyHearing`/`EnemyAI` — наследие предыдущей архитектуры (помечено `[Obsolete]`).

---

## 4. Реализованные системы (по файлам)

### 4.1. Аудио и эхолокация (`Assets/Scripts/Audio/`)

#### `EchoSystem.cs` — центральная система эхолокации
- Singleton `Instance`.
- `[ExecuteAlways]`, управляет глобалом `_EditMode` (1 в редакторе, 0 в игре).
- Параметр `_EchoSpeed` берётся из `EchoSettings` SO (7 по умолчанию); ссылка `_Player`.
- Список `WaveFront` (активные фронты), `_nextWaveId`.
- Массивы окклюдеров `_occluderData[256]`, `_occluderCount`.
- Пул `LineRenderer` (до 96 сегментов, `RingPointCount = 64`), создаётся в `Awake` только в Play Mode.
- `Update()`:
  - Обновляет каждый фронт: `Age += dt`, `Radius += speed*dt`, `Energy = Clamp01(1 - Age/LifeTime)`, `LifeTime = MaxRadius/speed`; удаляет при `Energy <= 0`.
  - Собирает окклюдеры: все `Collider2D` со `SpriteRenderer`, материал которых использует шейдер `Echo Depth/EchoReveal`; исключает объекты с `EnemyBase`/`ListenerAI` и имена, содержащие "Enemy".
  - Активирует `min(fronts, segments)` колец (LineRenderer, кольцо из 64 точек, альфа/толщина ~ Energy).
  - Записывает шейдер-глобалы (до 16 фронтов).
- `TriggerEcho(float maxRadius)` — создаёт новый `WaveFront` с заданным радиусом, без ограничения на один активный фронт.
- Публичный `GetActiveWaves()`.

#### `WaveFront.cs`
Структура фронта: `Id`, `Origin` (Vector2), `Radius`, `Speed`, `Energy`, `Age`, `MaxRadius`. (Удалены `InitialSpeed`, `InitialEnergy`, `Generation`, отражения.)

#### `SoundManager.cs`
- Singleton `Instance`.
- `EmitSound(...)`:
  - Воспроизводит клип через пул из 8 `AudioSource` на дочерних `Voice_*` (позиционирование события), авто-создание при пустом пуле.
  - Если `createEchoWave` — вызывает `EchoSystem.TriggerEcho(radius)`.
  - Если `createEchoWave` — вызывает `EchoSystem.TriggerEcho(radius)`.
  - Формирует `SoundEvent`, рассылает всем `ISoundListener` в радиусе (`Physics2D.OverlapCircleNonAlloc`, буфер 64) + зарегистрированным слушателям (fallback по дистанции).
- `RegisterListener`/`UnregisterListener`.
- Буфер `s_Results[64]`.

#### `SoundEvent.cs`, `SoundType.cs`, `ISoundListener.cs`
- `SoundEvent`: Position, Radius, Loudness, Type, Source, Time.
- `SoundType`: Step, Run, Click, Throw, Explosion, EcholocatorClick, MimicCopy, Taser.
- `ISoundListener`: `OnSoundHeard(SoundEvent)`.

### 4.2. Игрок (`Assets/Scripts/Player/`)

#### `PlayerMovement.cs`
- `Rigidbody2D`, `walkSpeed=5`, `runSpeed=8`.
- Input System: `OnMove(InputValue)`.
- `IsSprinting()` читает действие "Sprint".
- `FixedUpdate`: скорость = sprint ? runSpeed : walkSpeed; `rb.linearVelocity = moveInput.normalized * speed`.

#### `PlayerSoundSystem.cs`
- `[RequireComponent]` снят; звук идёт через `SoundManager` (без локального `PlaySound`).
- Настройки звуков (`SoundSettings`: Clip, MaxRadius, EchoDistance, Volume):
  - Step: MaxRadius 2, EchoDistance 1, Volume 0.3.
  - Run: MaxRadius 3.5, EchoDistance 0.75, Volume 0.6.
  - Click: MaxRadius 9, Volume 1.
- `OnMove`, `OnEcho` (Input System callbacks).
- `Update`: отслеживает пройденную дистанцию, при превышении `EchoDistance` проигрывает шаг/бег и эмитит звук (с эхо-волной).
- `OnEcho`: проигрывает клик и эмитит звук (createEchoWave=true).
- `PlaySound` через `AudioSource.PlayOneShot`.

#### `Taser.cs`
- Заряды: `_maxCharges=3`, перезарядка `_rechargeTime=20` сек при расходе всех.
- `_range=8`, `_noiseRadius=4`, `_createEchoWave=true`.
- Выстрел по `OnAttack` (ЛКМ/атака): луч `Physics2D.RaycastAll` по `_hitMask`, ближайший коллайдер; если реализует `IStunnable` — вызывает `Stun(sourcePosition)`.
- При выстреле эмитит звук `SoundType.Taser` (радиус шума 4).
- Визуальный луч: `LineRenderer` на 2 точки, включается на `_beamDuration=0.15` сек.
- ЛКМ-позиция берётся из `Mouse.current` (Input System), fallback — позиция игрока.

#### `EchoInputReceiver.cs`
Пустой MonoBehaviour (функционал перенесён в `PlayerSoundSystem`).

### 4.3. Враги (`Assets/Scripts/Enemy/`)

#### `EnemyBase.cs`
- Базовый абстрактный класс: ссылки `_Rigidbody`, `_SpriteRenderer`, `_Collider`.
- Генерация спрайта-заглушки (красный квадрат 32×32), если спрайт не назначен.
- Движение: `MoveTowards(target, speed)` ... raycast по `PhysicsLayers.WallMask` (вместо `LayerMask.GetMask("Walls")`).
- Обнаружение застревания: если смещение < `_StuckDistanceThreshold` дольше `_StuckTimeThreshold` → `IsStuck`.
- `ClearStuck()`.

#### `EnemyAI.cs` (устаревший)
- `[Obsolete]` абстрактный класс, наследует `EnemyBase`. Машина состояний: Patrolling/Investigating/ReturningToPatrol/Stunned. Патрулирование по `PatrolPath`, реакция на `SoundEvent` через `OnSoundHeard`. Не используется текущим ListenerAI.

#### `EnemyHearing.cs`
- Реализует `ISoundListener`, регистрируется в `SoundManager` при включении.
- Проверяет радиус слуха и чувствительность по типу звука (`SoundTypeSensitivity`).
- Вызывает `_AI.OnSoundHeard(evt)` (для старой архитектуры).

#### `EnemyAggression.cs`
- Отслеживает интерес врага (`_currentInterest`) на основе эхо-волн из `EchoSystem`.
- Параметры: `_decayRate=0.4`, пороги slow/fast (1.0/3.0), max 4.5, блокировка стенами (`_wallMask`).
- В `Update`: интерес затухает; для каждой новой волны (по `Id`) проверяет, достигла ли волна врага (расстояние от Origin до позиции врага <= Radius волны) и нет ли стены между; при попадании увеличивает интерес на `wave.Energy`, запоминает `LastHeardPos = wave.Origin`.
- `IsAggressive`, `SetAggressive`, эффективные пороги (×0.7 в агрессивном режиме).
- Отслеживает обработанные волны в `HashSet<int>`.

#### `ListenerAI.cs`
- Наследует `EnemyBase`, реализует `IStunnable`. Основной враг «Слухач».
- Состояния: `Patrolling`, `ChasingSlow`, `ChasingFast`, `Returning`, `Stunned`.
- Фазы оглушения: `Rest` (10 сек, серый), `Awakening` (3 сек, пульсация), `Recovery` (5 сек, красный), затем `EndStun`.
- Патрулирование: по `PatrolArea` (случайные точки в радиусе, с проверкой стен), ожидание `_minWaitTime.._maxWaitTime`.
- Преследование: к `LastHeardPos` через `PatrolArea.GetReachablePoint` (срезка до стены).
- Пост-оглушение: 30 сек ускорения ×1.3, агрессивный режим.
- Визуал через `MaterialPropertyBlock` (`_ContourColor`): серый/красный/пульсация/восстановление.
- `Stun(sourcePosition)`: если уже оглушён — продлевает фазу Rest; иначе начинает оглушение.
- Реакция на интерес: `interest >= fastThreshold → ChasingFast`, `>= slowThreshold → ChasingSlow`, `< slowThreshold` при преследовании → `Returning`.
- Застревание во время преследования → `Returning`.

#### `PatrolArea.cs`
- Зона патрулирования: центр, радиус, min/max время ожидания, маска стен через `PhysicsLayers`.
- `PickNextPoint()`: случайная точка в круге, проверка прямой видимости (raycast), при стене — точка у стены.
- `GetReachablePoint(target)`: срезка пути до стены.

#### `PatrolPath.cs`
- Массив `_Waypoints` (Transform[]), гизмо-отрисовка маршрута.

### 4.4. Интерфейсы

#### `Interfaces/IStunnable.cs`
- `Stun(Vector3 sourcePosition)`.

### 4.5. Визуал

#### `Shaders/EchoReveal.shader` (URP 2D, `Universal2D` light mode)
- Свойства: `_MainTex`, `_ContourColor`.
- Глобальные данные (CBUFFER `GlobalEchoData`): `_WaveCount`, `_WaveCenters[32]`, `_WaveRadii[16]`, `_WaveEnergies[16]`, `_OccluderCount`, `_OccluderData[256]`, `_EditMode`.
- В Edit Mode (`_EditMode > 0.5`) — показывает спрайт с `_ContourColor`.
- В Play Mode:
  - Для каждого пикселя и каждой волны: если `waveDelta = radius - dist >= 0` (внутри волны) — кандидат на подсветку с brightness = energy.
  - Окклюзия: AABB-тест (slab method) для каждого окклюдера; если окклюдер строго между origin и пикселем (`tmin > 0.001`, `tmax < 1.0`) — волна блокируется. Самообъект (пиксель внутри его AABB) пропускается.
  - Максимум brightness по волнам; если <= 0 — discard.
  - Итоговый цвет = `_ContourColor.rgb * brightness * tex.rgb`, альфа = `tex.a`.
- Подсветка «внутри объекта» (не контур), без отражений/рейкастов.

#### Материалы
- `Mat_EchoReveal`-подобные: `Mat_EchoWave`, `Mat_EchoWaveLine`, `Mat_EchoWaveMask`, `Mat_EchoMaskVisual_Unlit`, `Mat_WallOccluder`, `Mat_Walls`, `Mat_FloorBlack`, `Mat_Player`, `Mat_Enemy`, `Mat_Loot`.

#### Слои (TagManager)
- Слои: `Default`, `Walls`, `EchoMask`, `EchoLitMask`, `EchoMaskVisualLayer`.
- Сортировочные слои: `Default`, `MaskVisual`.

---

## 5. Сцена SampleScene (состав)

Объекты верхнего уровня (по имени):
- `Main Camera`, `CM vcam1` (Cinemachine 2D).
- `Global Light 2D` (глобальный свет, низкая интенсивность).
- `EchoManager` (EchoSystem).
- `SoundManager`.
- `Player` (PlayerMovement, PlayerSoundSystem, Taser, Rigidbody2D, Collider2D, SpriteRenderer, Light2D halo, дочерний `TaserBeam` LineRenderer).
- `Player Halo`.
- `Enemy` (ListenerAI, EnemyAggression, PatrolArea, SpriteRenderer, Rigidbody2D, Collider2D) + `Waypoints`/`Waypoint_0..3`.
- `Loot` (тестовый объект с материалом EchoReveal).
- `LevelGeometry`: `Floor`, стены `WallLeft (0..5)`, `WallRight`, `WallTop`, `WallBottom`.
- `EchoWave`, `EchoWaveQuad` (тестовые/визуальные объекты).

---

## 6. Ввод (Input System)

Файл `Assets/InputSystem_Actions.inputactions` (назначен в EditorBuildSettings). Действия, используемые кодом:
- `Move` → `PlayerMovement.OnMove`, `PlayerSoundSystem.OnMove`.
- `Sprint` → проверяется в `PlayerMovement.IsSprinting()` и `PlayerSoundSystem`.
- `Echo` → `PlayerSoundSystem.OnEcho` (щелчок).
- `Attack` → `Taser.OnAttack` (выстрел тазером).
- `Mouse` (позиция) → `Taser` (Input System `Mouse.current`).

---

## 7. Зависимости (Packages)

Ключевые: URP 17.3.0, Input System 1.19.0, Cinemachine 3.1.7, 2D Sprite/Animation/Tilemap, Test Framework 1.6.0, AnkleBreaker MCP for Unity (редакторский плагин, не часть игры).

---

## 8. Статус относительно плана

Реализовано (по `DevPlan.md` / `DevPlanStep3.md` / `PROJECT_PLAN.md`):
- [x] Unity 2D URP проект, тестовая сцена.
- [x] Движение игрока (WASD), коллизии, спринт.
- [x] Камера Cinemachine 2D (следование, демпфирование).
- [x] Глобальный свет (тёмная сцена) + ореол игрока.
- [x] Многоволновая эхолокация (до 16 фронтов), затухание по энергии.
- [x] Подсветка внутри объектов (не контуры) через шейдер.
- [x] Окклюзия объектами (AABB).
- [x] Звук игрока: шаги, бег, щелчок (клипы/радиусы/интервалы/громкость).
- [x] Каждый звук порождает эхо-фронт с соответствующим MaxRadius.
- [x] SoundManager с рассылкой SoundEvent слушателям.
- [x] Базовый враг «Слухач»: патрулирование по зоне, реакция на эхо-волны, агрессия, преследование slow/fast, возврат.
- [x] Оглушение тазером (фазы Rest/Awakening/Recovery, визуал, пост-оглушение).
- [x] Тазер: заряды, перезарядка, луч, шум.
- [x] Патрульная зона (PatrolArea) со случайными точками и проверкой стен.

Не реализовано (по GDD/roadmap):
- [ ] Процедурная генерация этажей (комнаты + коридоры).
- [ ] Другие враги: Эхолокатор, Дрожащий, Мимик, босс «Тишина».
- [ ] Инвентарь/слоты предметов (камень, сонар-импульс, шок-заряд, приманка, световая вспышка).
- [ ] Лагерь/сейф-зона, чекпоинты, мета-прогрессия (ящик припасов, чертежи).
- [ ] UI (меню, слоты, счётчики).
- [ ] Звуковой дизайн (пространственное аудио, клипы, музыка) — только заглушки.
- [ ] Призрак-память карты (тусклые контуры после затухания).
- [ ] Аккустика этажей (распространение звука в зависимости от геометрии).

---

## 9. Технические заметки и известные проблемы

- `EnemyAI`, `EnemyHearing`, `EchoInputReceiver` удалены (A6); `EchoInputReceiver` больше не существует.
- `EchoInputReceiver` пустой — функционал перенесён в `PlayerSoundSystem` (избегает двойного триггера).
- `Taser` при отсутствии `_beam` создаёт `LineRenderer` вручную; материал может быть null — есть fallback на `Sprites/Default`.
- Окклюдеры собираются каждый кадр через `Object.FindObjectsOfType<Collider2D>()` — потенциальная проблема производительности на больших сценах.
- Лимит 16 одновременных фронтов (размер шейдерных массивов); при превышении лишние фронты не передаются в шейдер (но живут в списке).
- Пул LineRenderer — 96 сегментов, `RingPointCount = 64`.
- Рабочая копия содержит незакоммиченные изменения: правки EchoSystem (исключение врагов из окклюдеров), ListenerAI (визуал через MaterialPropertyBlock), Taser (материал луча, позиция мыши), а также изменения сцены.
- Ветка `enemy` содержит коммиты `base enemy` и `emproved enemy and added taser` поверх `main`.

---

## 10. Ключевые файлы для дальнейшей работы

| Файл | Роль |
|---|---|
| `Assets/Scripts/Audio/EchoSystem.cs` | Центр эхолокации |
| `Assets/Scripts/Audio/SoundManager.cs` | Рассылка звуков |
| `Assets/Scripts/Player/PlayerSoundSystem.cs` | Звук игрока |
| `Assets/Scripts/Player/Taser.cs` | Тазер |
| `Assets/Scripts/Enemy/ListenerAI.cs` | AI Слухача |
| `Assets/Scripts/Enemy/EnemyAggression.cs` | Агрессия/интерес |
| `Assets/Shaders/EchoReveal.shader` | Визуализация эха |
| `Assets/Scenes/SampleScene.unity` | Тестовая сцена |
| `Assets/InputSystem_Actions.inputactions` | Ввод |

---

*Документ сгенерирован автоматически по анализу кодовой базы. Обновлять при существенных изменениях.*
