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

# ===================== v1.1.0: +80 шприцов (101–180) =====================
sec("Плавное лечение и регенерация конечностей")
fx("Медленное лечение", "30 секунд очень плавно залечивает все присоединённые конечности.", 30, "", "c.Mend(0.08f);")
fx("Среднее лечение", "20 секунд ровного лечения конечностей.", 20, "", "c.Mend(0.2f);")
fx("Быстрое лечение", "10 секунд интенсивного лечения конечностей.", 10, "", "c.Mend(0.5f);")
fx("Волна исцеления", "12 секунд: каждые 2 секунды конечности получают порцию лечения.", 12, "", "if (c.Every(2f)) c.Mend(8f);")
fx("Регенерация конечностей", "40 секунд: плавно лечит, срастает кости, закрывает раны и по одной ПРИШИВАЕТ отделённые части тела, которые остались в сцене (подтягивает к культе и присоединяет сустав). Части, которые игра спрятала при разрушении, не возвращает.", 40,
   "", "c.Mend(0.12f); c.Reattach(false); if (c.Every(2f)) c.Bones(); if (c.Every(1f)) c.Wounds();")
fx("Ростки", "45 секунд: чем сильнее повреждена конечность (вплоть до нуля здоровья), тем быстрее она лечится; отделённые части пришивает по одной, в том числе спрятанные игрой при разрушении («утраченные»), если их объект остался в сцене.", 45, "", "c.Regrow(0.1f); c.Reattach(true);")
fx("Отращивание-плюс", "60 секунд: ускоренное лечение сильно повреждённых конечностей, костей и ран, зелёное свечение кожи; пришивает отделённые и спрятанные игрой части по одной (объект должен остаться в сцене).", 60,
   "", "c.Regrow(0.2f); c.Reattach(true); if (c.Every(1.5f)) c.Bones(); if (c.Every(1f)) c.Wounds(); c.Tint(Color.Lerp(Color.white, new Color(0.5f, 1f, 0.5f, 1f), 0.5f + 0.5f * Mathf.Sin(c.T * 3f)));")
fx("Заживин", "15 секунд: каждые полсекунды закрывает раны и останавливает кровотечение.", 15, "", "if (c.Every(0.5f)) c.Wounds();")
fx("Кровоостанов", "20 секунд непрерывно останавливает кровотечение во всех конечностях.", 20,
   "", "foreach (LimbBehaviour l in c.Limbs) { if (FxRunner.Attached(l)) l.CirculationBehaviour.HealBleeding(); }")
fx("Костный клей", "25 секунд срастает кости каждые полсекунды, кости становятся в 2 раза крепче.", 25, "c.BreakMul(2f);", "if (c.Every(0.5f)) c.Bones();")
fx("Пластырь", "Мгновенно закрывает все раны и синяки и добавляет 10 здоровья.", 0,
   "foreach (LimbBehaviour l in c.Limbs) { if (FxRunner.Attached(l)) { l.CirculationBehaviour.HealBleeding(); l.CirculationBehaviour.StabWoundCount = 0; l.CirculationBehaviour.GunshotWoundCount = 0; l.BruiseCount = 0; } } c.Mend(10f);")
fx("Гематоген", "20 секунд: синяки сходят каждую секунду, конечности слегка лечатся.", 20,
   "", "if (c.Every(1f)) { foreach (LimbBehaviour l in c.Limbs) { if (FxRunner.Attached(l)) l.BruiseCount = 0; } } c.Mend(0.05f);")
fx("Чистая кожа", "20 секунд смывает ожоги, кислоту и гниение кожи.", 20, "", "c.Clean(0.02f);")
fx("Ожоголечин", "15 секунд быстро снимает ожоги кожи.", 15,
   "", "foreach (LimbBehaviour l in c.Limbs) { if (FxRunner.Attached(l)) l.PhysicalBehaviour.BurnProgress = Mathf.Max(0f, l.PhysicalBehaviour.BurnProgress - 0.03f); }")
fx("Реаниматор", "Мгновенно поднимает конечности с нулевым здоровьем до 30%, срастает кости, закрывает раны, снимает шок.", 0,
   "foreach (LimbBehaviour l in c.Limbs) { if (FxRunner.Attached(l) && l.Health <= 0f) l.Health = l.InitialHealth * 0.3f; } c.Bones(); c.Wounds(); c.P.ShockLevel = 0f;")
fx("Второй шанс", "60 секунд: конечность, упавшая ниже 10% здоровья, поднимается до 60% и перестаёт кровоточить.", 60,
   "", "c.Rescue(0.1f, 0.6f); if (c.Every(0.5f)) c.Wounds();")
fx("Регенерация по очереди", "30 секунд: каждые 3 секунды одна конечность целиком восстанавливает здоровье.", 30,
   "", "if (c.Every(3f)) { LimbBehaviour l = c.Limbs[(int)(c.T / 3f) % c.Limbs.Length]; if (FxRunner.Attached(l)) l.Health = l.InitialHealth; }")
fx("Живая вода", "Мгновенно: полное здоровье, кости, раны, кожа и онемение приведены в порядок.", 0, "c.FullRecover();")
fx("Мёртвая вода", "10 секунд: останавливает кровь и боль, но суставы становятся вялыми.", 10,
   "c.MotorMul(0.3f);", "c.P.PainLevel = 0f; if (c.Every(0.5f)) c.Wounds();")
fx("Фотосинтез", "40 секунд: кожа зеленеет, конечности тихо лечатся.", 40, "c.Tint(new Color(0.55f, 1f, 0.55f, 1f));", "c.Mend(0.1f);")

sec("Баффы силы")
fx("Сила I", "30 секунд: моторы суставов в 1.25 раза сильнее.", 30, "c.MotorMul(1.25f);")
fx("Сила II", "30 секунд: моторы суставов в 1.5 раза сильнее.", 30, "c.MotorMul(1.5f);")
fx("Сила III", "30 секунд: моторы суставов вдвое сильнее.", 30, "c.MotorMul(2f);")
fx("Сила IV", "30 секунд: моторы суставов втрое сильнее.", 30, "c.MotorMul(3f);")
fx("Сила V", "20 секунд: моторы суставов в 4 раза сильнее.", 20, "c.MotorMul(4f);")
fx("Руки-молоты", "25 секунд: руки втрое сильнее.", 25, "c.MotorPart(\"Arm\", 3f);")
fx("Ноги-пружины", "25 секунд: ноги втрое сильнее.", 25, "c.MotorPart(\"Leg\", 3f);")
fx("Железная шея", "25 секунд: голова держится в 4 раза крепче.", 25, "c.MotorPart(\"Head\", 4f);")
fx("Стальной корпус", "25 секунд: туловище втрое сильнее.", 25, "c.MotorPart(\"Body\", 3f);")
fx("Мёртвая хватка", "25 секунд: предплечья в 5 раз сильнее.", 25, "c.MotorPart(\"LowerArm\", 5f);")
fx("Тяжеловес", "20 секунд: масса в 2.5 раза больше, моторы вдвое сильнее.", 20, "c.MassMul(2.5f); c.MotorMul(2f);")
fx("Пушинка-силач", "20 секунд: масса 40%, но моторы вдвое сильнее.", 20, "c.MassMul(0.4f); c.MotorMul(2f);")
fx("Гигант", "25 секунд: тяжёлое и прочное тело с втрое сильными моторами.", 25, "c.MassMul(3f); c.MotorMul(3f); c.BreakMul(2f);")
fx("Титан", "30 секунд: сила x2.5, кости x3, пули почти не берут.", 30, "c.MotorMul(2.5f); c.BreakMul(3f); c.ShotMul(0.3f);")
fx("Сердце быка", "30 секунд: сила x1.8 и полное отсутствие боли.", 30, "c.MotorMul(1.8f);", "c.P.PainLevel = 0f;")
fx("Адреналиновый удар", "15 секунд: сила x2.2, адреналин на максимуме.", 15, "c.MotorMul(2.2f);", "c.P.AdrenalineLevel = 1f; c.P.PainLevel = 0f;")
fx("Нарастающая сила", "40 секунд: сила плавно растёт от x1 до x4.", 40, "", "c.MotorMul(1f + 3f * (c.T / 40f));")
fx("Затухающая сила", "30 секунд: сила плавно падает от x4 до x1.", 30, "", "c.MotorMul(4f - 3f * (c.T / 30f));")
fx("Пульсирующая сила", "30 секунд: сила качается между x0.5 и x3.5.", 30, "", "c.MotorMul(2f + 1.5f * Mathf.Sin(c.T * 3f));")
fx("Рывок силы", "20 секунд: каждые 3 секунды секундный всплеск силы x4.", 20, "", "c.MotorMul((c.T % 3f) < 1f ? 4f : 1.2f);")

sec("Баффы регенерации и стойкости")
fx("Ускоренное заживление I", "40 секунд: быстрее регенерация и лёгкое лечение.", 40, "c.RegenAdd(1f);", "c.Mend(0.03f);")
fx("Ускоренное заживление II", "40 секунд: заметно быстрее регенерация и лечение.", 40, "c.RegenAdd(2f);", "c.Mend(0.06f);")
fx("Ускоренное заживление III", "40 секунд: высокая скорость регенерации и лечения.", 40, "c.RegenAdd(4f);", "c.Mend(0.1f);")
fx("Ускоренное заживление IV", "40 секунд: очень высокая скорость регенерации и лечения.", 40, "c.RegenAdd(8f);", "c.Mend(0.2f);")
fx("Ускоренное заживление V", "40 секунд: предельная скорость регенерации и лечения.", 40, "c.RegenAdd(16f);", "c.Mend(0.4f);")
fx("Кровь в жилах", "30 секунд: тело краснеет и быстро лечится.", 30, "c.Tint(new Color(1f, 0.55f, 0.55f, 1f));", "c.Mend(0.12f);")
fx("Тролль", "45 секунд: ускоренное восстановление повреждённых конечностей, тело тяжелеет в 1.5 раза.", 45, "c.RegenAdd(5f); c.MassMul(1.5f);", "c.Regrow(0.15f);")
fx("Росомаха", "30 секунд: быстрое восстановление конечностей, костей и ран, сила x1.3.", 30,
   "c.MotorMul(1.3f);", "c.Regrow(0.3f); if (c.Every(0.5f)) { c.Bones(); c.Wounds(); }")
fx("Саламандра", "40 секунд: смывает ожоги и кислоту, тело лечится.", 40, "", "c.Clean(0.03f); c.Mend(0.1f);")
fx("Панцирь", "30 секунд: кости x3 прочнее, урон от пуль 30%.", 30, "c.BreakMul(3f); c.ShotMul(0.3f);")
fx("Стойкость I", "40 секунд: кости в 1.5 раза прочнее.", 40, "c.BreakMul(1.5f);")
fx("Стойкость II", "40 секунд: кости в 2.5 раза прочнее.", 40, "c.BreakMul(2.5f);")
fx("Стойкость III", "40 секунд: кости в 5 раз прочнее.", 40, "c.BreakMul(5f);")
fx("Гранитная кожа", "30 секунд: кости x3, пули 10%, тело на 30% тяжелее.", 30, "c.ShotMul(0.1f); c.BreakMul(3f); c.MassMul(1.3f);")
fx("Второе дыхание", "30 секунд: шок и боль обнулены, плавное лечение.", 30, "", "c.P.ShockLevel = 0f; c.P.PainLevel = 0f; c.Mend(0.05f);")
fx("Железная воля", "40 секунд: боль и шок не действуют, адреналин держится на половине.", 40, "", "c.P.PainLevel = 0f; c.P.ShockLevel = 0f; c.P.AdrenalineLevel = Mathf.Max(c.P.AdrenalineLevel, 0.5f);")
fx("Мерцающая броня", "45 секунд: каждые 3 секунды секунду полной неуязвимости.", 45, "", "c.Immune(c.T % 3f < 1f);")
fx("Криорегенерация", "30 секунд: очень быстрое лечение, но моторы вдвое слабее.", 30, "c.MotorMul(0.5f);", "c.Mend(0.3f);")
fx("Автоаптечка", "60 секунд: каждые 2 секунды конечности ниже 25% здоровья поднимаются до 75%.", 60, "", "if (c.Every(2f)) c.Rescue(0.25f, 0.75f);")
fx("Вечный двигатель", "60 секунд: сила x1.2, кости x1.5, постоянная регенерация.", 60, "c.RegenAdd(3f); c.MotorMul(1.2f); c.BreakMul(1.5f);", "c.Mend(0.05f);")

sec("Боевые комбо-баффы")
fx("Воин", "30 секунд: сила x1.8, кости x2, урон от пуль 50%.", 30, "c.MotorMul(1.8f); c.BreakMul(2f); c.ShotMul(0.5f);")
fx("Танк", "30 секунд: масса x2, кости x4, пули 10%, сила x1.5.", 30, "c.MassMul(2f); c.BreakMul(4f); c.ShotMul(0.1f); c.MotorMul(1.5f);")
fx("Берсерк плюс", "20 секунд: сила x2.5, нет боли, но пули наносят в 1.5 раза больше урона; тело лечится.", 20,
   "c.MotorMul(2.5f); c.ShotMul(1.5f);", "c.P.AdrenalineLevel = 1f; c.P.PainLevel = 0f; c.Mend(0.05f);")
fx("Ниндзя", "30 секунд: гравитация 50%, сила x1.5, прыжок каждые 1.5 секунды.", 30, "c.Gravity(0.5f); c.MotorMul(1.5f);", "if (c.Every(1.5f)) c.Push(new Vector2(0f, 4f));")
fx("Охотник", "20 секунд: сила x1.6, тело тянется к курсору.", 20, "c.MotorMul(1.6f);", "c.Force((c.Cursor() - c.Center()).normalized * 5f);")
fx("Таран", "12 секунд: сила x3, мощная тяга к курсору, пули 50%.", 12, "c.MotorMul(3f); c.ShotMul(0.5f);", "c.Force((c.Cursor() - c.Center()).normalized * 6f);")
fx("Страж", "40 секунд: сила x1.5, 2 секунды неуязвимости из каждых 5.", 40, "c.MotorMul(1.5f);", "c.Immune(c.T % 5f < 2f);")
fx("Паладин", "40 секунд: золотое сияние, лечение, кости x2, сила x1.4.", 40, "c.Tint(new Color(1f, 0.9f, 0.5f, 1f)); c.BreakMul(2f); c.MotorMul(1.4f);", "c.Mend(0.1f);")
fx("Вампир-берсерк", "20 секунд: сила x2, быстрое лечение, тело темнеет.", 20, "c.MotorMul(2f); c.Tint(new Color(0.55f, 0.2f, 0.25f, 1f));", "c.Mend(0.2f);")
fx("Киборг", "40 секунд: серое металлическое тело, сила x3, масса x1.5, кости x4.", 40, "c.Tint(new Color(0.6f, 0.65f, 0.7f, 1f)); c.MotorMul(3f); c.MassMul(1.5f); c.BreakMul(4f);")
fx("Громила", "30 секунд: руки в 4 раза сильнее, масса x1.5.", 30, "c.MotorPart(\"Arm\", 4f); c.MassMul(1.5f);")
fx("Прыгун", "30 секунд: ноги втрое сильнее, прыжок каждую секунду.", 30, "c.MotorPart(\"Leg\", 3f);", "if (c.Every(1f)) c.Push(new Vector2(0f, 5f));")
fx("Гимнаст", "25 секунд: сила x2 и вращательные толчки.", 25, "c.MotorMul(2f);", "c.Spin(Mathf.Sin(c.T * 4f) * 0.8f);")
fx("Нерушимый", "20 секунд: кости в 8 раз прочнее, сила x1.2.", 20, "c.BreakMul(8f); c.MotorMul(1.2f);")
fx("Зверь", "30 секунд: коричневая шкура, сила x2, восстановление конечностей, гравитация x1.5.", 30, "c.Tint(new Color(0.75f, 0.55f, 0.35f, 1f)); c.MotorMul(2f); c.Gravity(1.5f);", "c.Regrow(0.1f);")
fx("Голем", "30 секунд: масса x4, сила x4, гравитация x1.5.", 30, "c.MassMul(4f); c.MotorMul(4f); c.Gravity(1.5f);")
fx("Призрачный воин", "25 секунд: полупрозрачное тело, гравитация 20%, сила x2.", 25, "c.Tint(new Color(1f, 1f, 1f, 0.5f)); c.Gravity(0.2f); c.MotorMul(2f);")
fx("Гладиатор", "40 секунд: сила x1.7, каждые 5 секунд лечение на 20.", 40, "c.MotorMul(1.7f);", "if (c.Every(5f)) c.Mend(20f);")
fx("Самурай", "30 секунд: каждые 4 секунды полсекунды силы x5 и неуязвимости.", 30, "", "bool burst = (c.T % 4f) < 0.5f; c.MotorMul(burst ? 5f : 1.5f); c.Immune(burst);")
fx("Спартанец", "60 секунд: кости x3, сила x2.2, лечение, без боли, пули 40%.", 60, "c.BreakMul(3f); c.MotorMul(2.2f); c.ShotMul(0.4f);", "c.P.PainLevel = 0f; c.Mend(0.08f);")

# ===================== v1.2.0: постоянные варианты =====================
# Для мгновенных лечащих эффектов постоянный вариант действует плавно (вместо разового скачка).
# Формат: имя -> (описание постоянной семантики, perm_start, perm_tick). Пустой start = ничего не делать при запуске цикла.
PERM = {
 "Целебный бальзам": ("плавное лечение конечностей без остановки", "", "c.Mend(0.1f);"),
 "Костоправ": ("раз в секунду срастает кости, плавно лечит", "", "if (c.Every(1f)) c.Bones(); c.Mend(0.05f);"),
 "Оживин": ("шок и боль плавно угасают, конечности плавно лечатся", "",
            "c.P.ShockLevel = Mathf.Max(0f, c.P.ShockLevel - 0.005f); c.P.PainLevel = Mathf.Max(0f, c.P.PainLevel - 0.005f); c.Mend(0.05f);"),
 "Пластырь": ("раз в секунду закрывает раны и синяки, плавно лечит", "", "if (c.Every(1f)) c.Wounds(); c.Mend(0.05f);"),
 "Реаниматор": ("плавно поднимает сильно повреждённые конечности, срастает кости и закрывает раны", "",
                "c.Regrow(0.08f); if (c.Every(1f)) { c.Bones(); c.Wounds(); } c.P.ShockLevel = Mathf.Max(0f, c.P.ShockLevel - 0.005f);"),
 "Живая вода": ("плавное полное восстановление: здоровье, кости, раны, кожа", "",
                "c.Regrow(0.25f); if (c.Every(1f)) { c.Bones(); c.Wounds(); } c.Clean(0.01f);"),
}
