# -*- coding: utf-8 -*-
"""Спецификация 100 эффектов. Тело эффекта — C#-код с контекстом `c` (FxRunner, см. src/Core.cs).
Кортеж: (название, описание, длительность_с, start, tick, end). Пустая строка = нет обработчика.
Длительность 0 = мгновенный эффект. Секции — для каталога."""

S = []
def sec(title): S.append(("#", title))
def fx(name, desc, dur, start="", tick="", end=""): S.append((name, desc, dur, start, tick, end))

sec("Лечение и защита")
fx("Целебный бальзам", "Мгновенно восстанавливает 40 здоровья каждой конечности.", 0, "c.Heal(40f);")
fx("Регенерат", "20 секунд плавно залечивает все конечности.", 20, "", "c.Heal(0.15f);")
fx("Костоправ", "Срастает все сломанные кости и чуть лечит.", 0,
   "foreach (LimbBehaviour l in c.Limbs) { if (l != null && l.Broken) l.HealBone(); } c.Heal(10f);")
fx("Антикислота", "10 секунд смывает кислотные ожоги кожи.", 10,
   "", "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.SkinMaterialHandler.AcidProgress = Mathf.Max(0f, l.SkinMaterialHandler.AcidProgress - 0.02f); }")
fx("Антигниль", "10 секунд откатывает гниение кожи.", 10,
   "", "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.SkinMaterialHandler.RottenProgress = Mathf.Max(0f, l.SkinMaterialHandler.RottenProgress - 0.02f); }")
fx("Оживин", "Сбрасывает шок и боль, возвращает человека в сознание.", 0,
   "c.P.ShockLevel = 0f; c.P.PainLevel = 0f; c.P.AdrenalineLevel = 1f; c.Heal(5f);")
fx("Анальгин-100", "25 секунд полного обезболивания.", 25,
   "", "c.P.PainLevel = 0f; foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Numbness = 1f; }")
fx("Берсерк", "15 секунд адреналина и усиленных моторов суставов.", 15,
   "c.MotorMul(1.6f);", "c.P.AdrenalineLevel = 1f; c.P.PainLevel = 0f;")
fx("Неуязвимость", "12 секунд полного иммунитета к урону.", 12, "c.Immune(true);", "", "c.Immune(false);")
fx("Бронекожа", "30 секунд: кости ломаются в 4 раза труднее.", 30, "c.BreakMul(4f);")
fx("Сердце льва", "20 секунд: конечность на грани гибели спасается и лечится до 50%.", 20, "",
   "foreach (LimbBehaviour l in c.Limbs) { if (l != null && l.Health < l.InitialHealth * 0.2f) l.Health = l.InitialHealth * 0.5f; }")
fx("Пуленепробиваемый", "30 секунд: урон от пуль почти нулевой.", 30, "c.ShotMul(0.02f);")
fx("Мишень", "30 секунд: пули наносят в 5 раз больше урона.", 30, "c.ShotMul(5f);")
fx("Быстрая регенерация", "40 секунд ускоренной регенерации конечностей.", 40, "c.RegenMul(6f);")
fx("Выравнивание", "10 секунд перераспределяет здоровье поровну между конечностями.", 10, "",
   "float sum = 0f; int n = 0; foreach (LimbBehaviour l in c.Limbs) { if (l != null) { sum += l.Health / l.InitialHealth; n++; } } if (n > 0) { float avg = sum / n; foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Health = Mathf.Lerp(l.Health, avg * l.InitialHealth, 0.05f); } }")

sec("Яды и повреждения")
fx("Яд-мини", "15 секунд медленного отравления.", 15, "", "c.Hurt(0.03f);")
fx("Кислотный укол", "12 секунд растворяет кожу кислотой.", 12, "",
   "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.SkinMaterialHandler.AcidProgress = Mathf.Min(1f, l.SkinMaterialHandler.AcidProgress + 0.01f); }")
fx("Гнилушка", "12 секунд ускоренного гниения кожи.", 12, "",
   "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.SkinMaterialHandler.RottenProgress = Mathf.Min(1f, l.SkinMaterialHandler.RottenProgress + 0.01f); }")
fx("Хрупкие кости", "30 секунд: кости ломаются от малейшего удара.", 30, "c.BreakMul(0.1f);")
fx("Шокер", "Мгновенный сильный шок.", 0, "c.P.ShockLevel = 1f;")
fx("Сонный порошок", "12 секунд глубокого шока — человек вырубается.", 12, "", "c.P.ShockLevel = 1f;")
fx("Болевой удар", "8 секунд максимальной боли.", 8, "", "c.P.PainLevel = 1f;")
fx("Раздавитель", "Мгновенно крушит случайную конечность.", 0, "LimbBehaviour l = c.RandomLimb(); if (l != null) l.Crush();")
fx("Слабость", "25 секунд: моторы суставов в 5 раз слабее.", 25, "c.MotorMul(0.2f);")
fx("Гильотина", "Отсекает случайную конечность.", 0, "LimbBehaviour l = c.RandomLimb(); if (l != null) l.Slice();")
fx("Перелом всего", "Мгновенно ломает кости во всех конечностях.", 0,
   "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Broken = true; }")
fx("Тонкая кожа", "20 секунд: конечности теряют здоровье при малейшей нагрузке.", 20, "", "c.Hurt(0.02f); c.BreakMul(0.3f);")

sec("Гравитация и масса")
fx("Лунная походка", "30 секунд пониженной гравитации.", 30, "c.Gravity(0.15f);")
fx("Невесомость", "25 секунд без гравитации, с лёгким дрейфом.", 25, "c.Gravity(0f);", "c.Spin(Mathf.Sin(c.T * 2f) * 0.3f);")
fx("Антигравий", "15 секунд: тело всплывает вверх.", 15, "c.Gravity(-0.3f);")
fx("Гравитон", "20 секунд: гравитация в 4 раза сильнее.", 20, "c.Gravity(4f);")
fx("Потолок", "6 секунд перевёрнутой гравитации.", 6, "c.Gravity(-1f);")
fx("Дыхание гравитации", "30 секунд: гравитация пульсирует от 0.2 до 2.", 30, "", "c.Gravity(1.1f + Mathf.Sin(c.T * 2f) * 0.9f);")
fx("Свинцовая кровь", "25 секунд: масса конечностей x5.", 25, "c.MassMul(5f);")
fx("Пушинка", "25 секунд: масса конечностей x0.2.", 25, "c.MassMul(0.2f);")
fx("Пульсар", "30 секунд: масса пульсирует от x0.3 до x3.", 30, "", "c.MassMul(1.65f + Mathf.Sin(c.T * 3f) * 1.35f);")
fx("Левитация", "20 секунд: тело зависает в воздухе.", 20, "", "c.Gravity(0f); c.DampVelocity(0.92f);")
fx("Парашют", "20 секунд: падение замедлено.", 20, "",
   "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null && rb.velocity.y < -2f) rb.velocity = new Vector2(rb.velocity.x, -2f); }")
fx("Планер", "20 секунд: горизонтальная скорость создаёт подъёмную силу.", 20, "",
   "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null && rb.velocity.y < 0f) rb.AddForce(Vector2.up * Mathf.Abs(rb.velocity.x) * rb.mass * 1.2f); }")

sec("Движение и силы")
fx("Реактивный", "8 секунд реактивной тяги вверх.", 8, "", "c.Force(new Vector2(0f, 22f));")
fx("Ракета", "Один мощный импульс вверх.", 0, "c.Push(new Vector2(0f, 25f));")
fx("Пружинка", "20 секунд: прыжок каждую секунду.", 20, "", "if (c.Every(1f)) c.Push(new Vector2(0f, 8f));")
fx("Вихрь", "8 секунд сильного вращения.", 8, "", "c.Spin(3f);")
fx("Волчок", "Мощный импульс вращения.", 0, "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddTorque(400f, ForceMode2D.Impulse); }")
fx("Магнит-курсор", "15 секунд: тело тянется к курсору мыши.", 15, "",
   "Vector2 m = c.Cursor(); foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddForce((m - rb.position).normalized * rb.mass * 18f); }")
fx("Антимагнит", "15 секунд: тело отталкивается от курсора.", 15, "",
   "Vector2 m = c.Cursor(); foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddForce((rb.position - m).normalized * rb.mass * 18f); }")
fx("Пинок вправо", "Мощный толчок вправо.", 0, "c.Push(new Vector2(20f, 3f));")
fx("Пинок влево", "Мощный толчок влево.", 0, "c.Push(new Vector2(-20f, 3f));")
fx("Маятник", "15 секунд качания вправо-влево.", 15, "", "c.Force(new Vector2(Mathf.Sin(c.T * 3f) * 10f, 0f));")
fx("Землетрясение", "10 секунд случайной тряски.", 10, "", "c.Force(UnityEngine.Random.insideUnitCircle * 6f);")
fx("Хмельной", "30 секунд пьяного кручения конечностей.", 30, "",
   "for (int i = 0; i < c.Limbs.Length; i++) { Rigidbody2D rb = FxRunner.Rb(c.Limbs[i]); if (rb != null) rb.AddTorque(Mathf.Sin(c.T * 2f + i) * 4f); }")
fx("Кузнечик", "20 секунд прыжков в случайные стороны.", 20, "",
   "if (c.Every(0.7f)) c.Push(new Vector2(UnityEngine.Random.Range(-6f, 6f), 9f));")
fx("Лифт", "20 секунд движения вверх-вниз.", 20, "", "c.Force(new Vector2(0f, Mathf.Sin(c.T * 1.5f) * 14f));")
fx("Зигзаг", "20 секунд толчков то вправо, то влево.", 20, "",
   "if (c.Every(0.5f)) c.Push(new Vector2(Mathf.Sign(Mathf.Sin(c.T * Mathf.PI)) * 10f, 2f));")
fx("Волна", "15 секунд бегущей волны по телу.", 15, "",
   "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddForce(new Vector2(0f, Mathf.Sin(c.T * 4f + rb.position.x * 2f) * 14f * rb.mass)); }")
fx("Метатель", "Одну случайную конечность выстреливает в сторону.", 0,
   "LimbBehaviour l = c.RandomLimb(); Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddForce(UnityEngine.Random.insideUnitCircle.normalized * rb.mass * 40f, ForceMode2D.Impulse);")
fx("Кувырок", "Импульс вперёд с закруткой.", 0, "c.Push(new Vector2(12f, 8f)); foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.AddTorque(-150f, ForceMode2D.Impulse); }")
fx("Нырок", "Резкий удар вниз.", 0, "c.Push(new Vector2(0f, -30f));")

sec("Форма тела и скорость")
fx("Взрыв изнутри", "Конечности разлетаются от центра тела.", 0, "c.Radial(18f, true);")
fx("Имплозия", "Конечности стягиваются к центру тела.", 0, "c.Radial(-18f, true);")
fx("Шарик", "10 секунд: тело сворачивается в комок.", 10, "", "c.Radial(-8f, false);")
fx("Звезда", "10 секунд: конечности растопыриваются.", 10, "", "c.Radial(8f, false);")
fx("Спираль", "10 секунд: конечности закручиваются вокруг центра.", 10, "",
   "Vector2 ctr = c.Center(); foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb == null) continue; Vector2 d = rb.position - ctr; Vector2 tan = new Vector2(-d.y, d.x).normalized; rb.AddForce(tan * rb.mass * 12f); }")
fx("Смола", "15 секунд вязкого замедления движений.", 15, "", "c.DampVelocity(0.9f);")
fx("Ускоритель", "6 секунд разгона: скорость растёт каждый шаг.", 6, "",
   "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null && rb.velocity.magnitude < 30f) rb.velocity *= 1.04f; }")
fx("Гироскоп", "20 секунд: гасит вращение и стабилизирует тело.", 20, "",
   "foreach (LimbBehaviour l in c.Limbs) { Rigidbody2D rb = FxRunner.Rb(l); if (rb != null) rb.angularVelocity *= 0.8f; }")
fx("Центрифуга", "12 секунд вращения без гравитации.", 12, "c.Gravity(0f);", "c.Spin(2f);")
fx("Супермотор", "20 секунд: моторы суставов в 3 раза сильнее.", 20, "c.MotorMul(3f);")
fx("Каменная кожа", "25 секунд: тяжело, прочно, но неповоротливо.", 25,
   "c.BreakMul(20f); c.MassMul(2f); c.MotorMul(0.7f); c.Tint(new Color(0.5f, 0.5f, 0.52f));")
fx("Пластилин", "20 секунд полностью обмякшего тела.", 20, "c.MotorMul(0.1f); c.Tint(new Color(1f, 0.6f, 0.75f));")
fx("Желе", "20 секунд дрожащего желе.", 20, "c.MotorMul(0.3f);", "c.Spin(Mathf.Sin(c.T * 8f) * 0.8f);")

sec("Цвет и видимость")
fx("Радужная кожа", "30 секунд переливов всех цветов радуги.", 30, "", "c.Tint(Color.HSVToRGB(Mathf.Repeat(c.T * 0.3f, 1f), 0.8f, 1f));")
fx("Призрак", "30 секунд полупрозрачности.", 30, "", "c.Tint(new Color(0.8f, 0.9f, 1f, 0.35f));")
fx("Золотая кожа", "40 секунд золотого блеска (и тяжести).", 40, "c.Tint(new Color(1f, 0.84f, 0.1f)); c.MassMul(2f);")
fx("Уголь", "30 секунд чёрной, как сажа, кожи.", 30, "c.Tint(new Color(0.15f, 0.15f, 0.15f));")
fx("Неон", "30 секунд пульсирующего зелёного свечения.", 30, "",
   "float k = 0.5f + 0.5f * Mathf.Sin(c.T * 5f); c.Tint(Color.Lerp(new Color(0.1f, 0.4f, 0.1f), new Color(0.3f, 1f, 0.3f), k));")
fx("Мигалка", "20 секунд красно-синих вспышек.", 20, "", "c.Tint(Mathf.Floor(c.T / 0.25f) % 2f == 0f ? new Color(1f, 0.1f, 0.1f) : new Color(0.1f, 0.2f, 1f));")
fx("Стробоскоп", "15 секунд: тело мерцает (видно/не видно).", 15, "",
   "c.Tint(Mathf.Floor(c.T / 0.1f) % 2f == 0f ? Color.white : new Color(1f, 1f, 1f, 0.05f));")
fx("Хамелеон", "30 секунд: каждая конечность своего меняющегося цвета.", 30, "",
   "c.TintEach(i => Color.HSVToRGB(Mathf.Repeat(i * 0.13f + c.T * 0.1f, 1f), 0.7f, 1f));")
fx("Заморозка", "20 секунд: ледяной цвет и вялые моторы.", 20, "c.Tint(new Color(0.6f, 0.85f, 1f)); c.MotorMul(0.3f);")
fx("Огненный", "15 секунд мерцания огня и адреналина.", 15, "",
   "c.Tint(Color.Lerp(new Color(1f, 0.2f, 0f), new Color(1f, 0.9f, 0.1f), UnityEngine.Random.value)); c.P.AdrenalineLevel = 1f;")
fx("Тень", "30 секунд: тёмный полупрозрачный силуэт и лёгкость.", 30, "c.Tint(new Color(0.2f, 0.1f, 0.3f, 0.6f)); c.Gravity(0.5f);")
fx("Леденец", "30 секунд розово-белых полос.", 30, "c.TintEach(i => i % 2 == 0 ? new Color(1f, 0.45f, 0.7f) : Color.white);")
fx("Закат", "30 секунд плавного перехода оранжевый-фиолетовый.", 30, "",
   "c.Tint(Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(0.55f, 0.2f, 0.8f), 0.5f + 0.5f * Mathf.Sin(c.T)));")
fx("Мрамор", "40 секунд: белая статуя, но тяжёлая.", 40, "c.Tint(new Color(0.95f, 0.95f, 0.97f)); c.MassMul(1.5f);")

sec("Время")
fx("Замедление", "10 секунд замедленного времени (x0.4).", 10, "c.SlowTime(0.4f);")
fx("Ускорение", "8 секунд ускоренного времени (x1.8).", 8, "c.SlowTime(1.8f);")
fx("Стоп-кадр", "2.5 секунды почти полной остановки времени.", 2.5, "c.SlowTime(0.05f);")
fx("Ритм времени", "12 секунд: время то замедляется, то ускоряется.", 12, "",
   "c.SlowTime(Mathf.Floor(c.T) % 2f == 0f ? 0.3f : 1.5f);")

sec("Нервы и реакции")
fx("Дрожь", "10 секунд случайных вздрагиваний конечностей.", 10, "", "if (c.Every(0.1f)) { LimbBehaviour l = c.RandomLimb(); if (l != null) l.Wince(3f); }")
fx("Мурашки", "Мгновенное вздрагивание всего тела.", 0, "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Wince(10f); }")
fx("Адреналиновая буря", "20 секунд максимального адреналина без боли.", 20, "", "c.P.AdrenalineLevel = 1f; c.P.PainLevel = 0f;")
fx("Онемение", "30 секунд: конечности ничего не чувствуют.", 30, "", "foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Numbness = 1f; }")
fx("Паника", "10 секунд: сильный шок и адреналин одновременно.", 10, "", "c.P.ShockLevel = 0.8f; c.P.AdrenalineLevel = 1f; if (c.Every(0.3f)) c.Push(UnityEngine.Random.insideUnitCircle * 5f);")
fx("Икота", "20 секунд: подпрыгивание каждые 1.3 секунды со вздрагиванием.", 20, "",
   "if (c.Every(1.3f)) { c.Push(new Vector2(0f, 6f)); foreach (LimbBehaviour l in c.Limbs) { if (l != null) l.Wince(4f); } }")
fx("Танцор", "20 секунд ритмичного раскачивания и подскоков.", 20, "",
   "if (c.Every(0.5f)) c.Push(new Vector2(Mathf.Sign(Mathf.Sin(c.T * 2f * Mathf.PI)) * 5f, 5f)); c.Spin(Mathf.Sin(c.T * 6f) * 1.2f);")
fx("Яблоко раздора", "8 секунд: чётные конечности тянет вправо, нечётные — влево.", 8, "",
   "for (int i = 0; i < c.Limbs.Length; i++) { Rigidbody2D rb = FxRunner.Rb(c.Limbs[i]); if (rb != null) rb.AddForce(new Vector2(i % 2 == 0 ? 9f : -9f, 0f) * rb.mass); }")
fx("Спячка", "20 секунд сна без боли, пока организм лечится.", 20, "", "c.P.ShockLevel = 1f; c.P.PainLevel = 0f; c.Heal(0.1f);")
fx("Рой", "15 секунд: словно кусает рой — подёргивания и случайные толчки.", 15, "",
   "if (c.Every(0.2f)) { LimbBehaviour l = c.RandomLimb(); if (l != null) l.Wince(6f); } c.Force(UnityEngine.Random.insideUnitCircle * 3f);")
fx("Бегун", "15 секунд стабильной тяги вперёд с мелкими подскоками.", 15, "",
   "c.Force(new Vector2(6f, 0f)); if (c.Every(0.4f)) c.Push(new Vector2(0f, 3f));")
