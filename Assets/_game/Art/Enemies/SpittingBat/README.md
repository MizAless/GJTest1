# Летучая мышь

Быстро приближается с дальней дистанции по плавному зигзагу с небольшим колебанием высоты. Примерно в 10 м замедляется, надувает горло и плюёт слизью. Для первого теста: подготовка 0,45 с, которую можно сбить попаданием, затем короткое окно восстановления. Тень остаётся на земле, прицел и хитбокс следуют за корпусом.

## Спрайты

Оригинальные PNG из встроенного imagegen скопированы без растровых правок. Reference — одновременно канон дизайна и нейтральный кадр полёта. Для взмаха использовать последовательность FlapUp → Reference → FlapDown → Reference. Импорт Unity: Single Sprite, PPU 1000, центральный pivot, Point, без mipmaps и компрессии.

## Промпты imagegen

Reference: One canonical full-body flying bat enemy sprite for a stylized dark western Unity 2.5D game. Crisp chunky hand-pixeled art, hard stepped pixel clusters, warm sunset highlights, charcoal brown fur, muted burgundy wing membranes with ochre edges, two pointed ears, two tiny amber eyes, olive green throat patch. Front-facing at eye level, centered with both wings spread horizontally in a neutral glide, two small feet tucked, full silhouette and generous clear margins. Readable at small scale. True transparent alpha, no floor, shadow, text, frame, or effects. One sprite.

Общий промпт поз, входное изображение Reference.png: Use attached canonical bat as character reference. Preserve exact face, pointed ears, amber eyes, brown fur, olive throat, burgundy membranes, ochre rim, proportions, pixel density, warm light, and front camera. Change only pose: <pose>. Keep the body's center and scale stable; full wings and ears with margins. One isolated sprite, genuine transparent alpha, no text, floor, shadow, particles or accessories.

- FlapUp: Both wings swept sharply up in a symmetric V at the top of a wingbeat.
- FlapDown: Both wings swept down below the shoulders at bottom of a wingbeat.

- Windup (Reference.png): Edit this canonical pixel bat sprite into an anticipation pose. Preserve identical body scale, center, eyes, ears, lighting and image framing. Half fold wings, tilt head back, visibly inflate the olive throat; closed mouth. Full body, alpha background, no particles.
- Spit: Head thrust toward camera, mouth open wide, throat deflated, wings spread for balance. No projectile in this image. PPU 1150 to compensate for the larger drawn head.
- Slime (no reference): One compact acid olive-green slime glob projectile with ochre-green core and dark stepped pixel outline, readable at a distance. No trail or shadow. Crisp chunky western video game pixel art, centered transparent sprite. PPU 1800.

- Slime update (built-in imagegen, input: original Slime.png): Edit the referenced pixel art slime projectile to look directly head-on, flying straight into the camera, strict axial view. Replace its horizontal teardrop with a compact nearly circular irregular stepped silhouette, width to height close to 1:1, no tails, spikes, or streaks. Centered olive-green jelly with chartreuse edge glints and diffuse golden-green core. Preserve chunky hard pixel clusters, lighting, canvas size and alpha transparency. Main opaque silhouette around 450 pixels diameter on a 1536x1024 canvas. No floor, background or text.

## Подключение в Unity

SpittingBat реализует EnemyBehaviour. Enemy по-прежнему отвечает за здоровье,
состояния, попадания и добычу. Корень остаётся на XZ, а тело, хитбокс и прицел
поднимаются на высоту полёта. Тень остаётся под корнем. Темп, дистанция, высота,
параметры зигзага, замах и урон вынесены в Resources/Enemies/SpittingBatSettings.asset.

На дистанции атаки мышь замирает и показывает Windup. Прямое попадание
сбрасывает замах и запускает паузу перед следующей попыткой. Слизь летит к
неподвижному герою, наносит урон при долёте и исчезает, если мышь погибает.
Заморозка останавливает саму мышь, выпущенная слизь продолжает полёт.

EnemySpawnTable заменяет третьего участника нечётных групп со второй волны,
только если у него 30 HP. Костяной прыгун остаётся в чётных группах.

Tools → Prototype → Enemies → Build spitting bat assets создаёт недостающие
ассеты и регистрирует правило спавна. Существующие настройки и префаб сохраняются.

Колонна появления циклически смещается между группами. С каждой мышью
варьируются стартовые фазы по X/Y, амплитуда и период зигзага.
