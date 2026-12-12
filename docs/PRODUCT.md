# Product rules
 
## Topics and sources
- Source: Wikipedia featured feed `https://en.wikipedia.org/api/rest_v1/feed/featured/{yyyy}/{mm}/{dd}`, section `mostread`.
- `mostread` can be absent for the current day: fall back to previous days (max 3).
- Popularity = daily views; show rank and the view history trend as "why trending".
- Из рейтинга исключаются главная и служебные страницы, а также заголовки, начинающиеся с «Deaths in » или «List of » (без учёта регистра).
- Source materials: article text split into numbered fragments, plus images with URL, author, license, file page.
- Для снимка используются абзацы статьи. Заголовки, разделы без текста, фрагменты короче 60 символов или с двоеточием в конце, а также разделы Notes, References, External links, See also и Further reading с подразделами отбрасываются. Оставшиеся фрагменты нумеруются подряд с 1 и в таком виде показываются в деталях темы.
- Известное ограничение — используются только прозаические абзацы статьи. Таблицы и списки пропускаются.
- В снимок попадают только JPEG, PNG и WebP шириной от 400 пикселей. По названию файла исключаются логотипы, флаги, значки, карты и служебная графика защиты и обслуживания.
- Обязательны автор, адрес файла, страница файла, лицензия и непустое описание ImageDescription. Описание и атрибуция сохраняются без HTML.
- Разрешены CC BY, CC BY-SA, CC0 и общественное достояние (public domain), включая региональные варианты. Файлы с NonFree, fair use или неизвестной лицензией пропускаются.
- Для генерации требуется не менее `Generation__MinImages` отобранных изображений (по умолчанию 4) и `Generation__MinTextLength` символов (по умолчанию 8000, сумма длин очищенных фрагментов без разделителей).
  В деталях темы `isEligible` показывает готовность снимка, `ineligibilityReason` содержит все причины отказа или null. При нехватке материалов причина видна рядом с отключённой кнопкой генерации.
- Store a snapshot (URL, retrieved date) so facts stay verifiable.
- Topic source is an interface. If the network is unavailable, show the error with Retry; the demo topic stays usable.
 
## Demo mode
- On first start an empty database is seeded from a committed JSON file: one topic with source materials,
  images with attribution, and 5 quizzes that are ready for publication. Labeled "Demo". Seeding is idempotent.
- The seed is exported from a real generation run and reviewed by the user. Never hand-invent facts or quotes.
- Without a model: playing, editing, source review and adaptation all work; "Generate" is disabled
  and explains which settings to fill in.
- With `Llm__BaseUrl` and `Llm__Model` set (plus `Llm__ApiKey` for cloud), the full pipeline is available.
 
## Mechanics and scoring
- `MultipleChoice`: 4 options, 1 correct. 100 points.
- `TrueFalse`: 100 points, -50 if wrong (quiz total never below 0).
- `ImageReveal`: blurred image, guess among 4. 150 points, -50 per extra reveal, minimum 50.
- Сервер записывает каждое дополнительное раскрытие изображения до ответа и начисляет баллы по сохранённому счётчику.
- Scoring is computed on the server. Correct answers are not sent before the player answers.
 
## Five quizzes per topic
Quick Facts (MultipleChoice), True or False (TrueFalse), Picture Guess (ImageReveal),
Deep Dive (MultipleChoice, details), Mixed Challenge (по два вопроса каждой из трёх механик).
В пуле Picture Guess от 4 до 6 вопросов, по одному изображению на вопрос. В остальных викторинах по 6 вопросов (по 2 на каждый уровень сложности от 1 до 3). В попытке всегда 4 вопроса.
Попытка выбирает неиспользованный вопрос ближайшей к целевой сложности. При равном расстоянии выбирает более лёгкий вопрос, а при одинаковой сложности следует порядку пула. В попытке сохраняются целевая и фактическая сложности каждого вопроса.
If a topic lacks images, fail the image stage with a clear message; never invent images.
 
Для Picture Guess выбираются разные изображения по убыванию длины описания. Минимум — четыре, даже при меньшем значении настройки. На каждом уровне по одному вопросу, оставшиеся распределяются от лёгкого к сложному. Изображения могут повторяться между викторинами, внутри одной викторины они различны.
Сервер назначает поровну истинных и ложных утверждений (3+3 и 1+1 в Mixed Challenge) и формирует варианты True/False. Для остальных механик варианты перемешиваются один раз перед сохранением. Если правильный вариант длиннее пяти символов без пробелов по краям, его полное вхождение в текст вопроса запрещено без учёта регистра.

## Grounding
- Окно для текстовых вопросов идёт вперёд от начала области статьи в пределах `Generation__MaxSourceChars`. Окна могут перекрываться. Если в статье есть четыре фрагмента, сервер включает в окно как минимум четыре, насколько позволяет бюджет. У конца статьи начало области при необходимости сдвигается к началу последних четырёх фрагментов. Длинные фрагменты сокращаются, если иначе в окно не поместятся четыре. В Mixed Challenge выдержки и описания изображений входят в общий бюджет.
- Сервер равномерно распределяет фрагменты окна между текстовыми позициями, а при нехватке фрагментов повторяет обход по порядку. `assignedFragmentNumber` подсказывает модели, откуда взять цитату. Сервер ищет её сначала в назначенном фрагменте, затем по порядку в остальных фрагментах окна. Он определяет `FragmentId` по найденному фрагменту и сохраняет точную подстроку источника вместе с его пунктуацией и пробелами. Цитата, которой нет в окне, отклоняется.
- При поиске цитаты фигурные одинарные и двойные кавычки приравниваются к прямым. Короткое и длинное тире и знак минуса приравниваются к дефису, а символ многоточия к трём точкам. Неразрывные, узкие неразрывные и тонкие пробелы приравниваются к обычному пробелу, а последовательности пробельных символов сворачиваются в один пробел. Слова и регистр должны совпадать.
- Ложное утверждение меняет одну ключевую деталь исходного факта — имя, число или дату. Если утверждение и цитата после нормализации типографики и пробелов и без учёта регистра совпадают или одно содержит другое, вопрос отклоняется.
- Для ImageReveal сервер сохраняет описание изображения как доказательство и подбирает фрагмент по максимальному пересечению уникальных слов. При равенстве берётся первый по номеру.
- Точные совпадения текста между вопросами MultipleChoice и TrueFalse отклоняются в пределах одной викторины и между викторинами задания. Вопросы ImageReveal могут иметь одинаковые формулировки, их различают изображения. Одинаковые после нормализации цитаты отклоняются в пределах одной викторины. При повторе цитаты сервер указывает номер принятого вопроса и просит использовать другое предложение или факт. Повторяющиеся варианты и нарушение правила единственного правильного ответа также отклоняются.
- После основной генерации допускается до `Generation__MaxRegenerationRounds` раундов исправления (по умолчанию 2, при 0 исправления отключены). Каждый раунд затрагивает только отклонённые позиции и сохраняет их назначения фрагментов. Модель получает тексты и цитаты всех принятых вопросов в `ACCEPTED_QUESTIONS`. После последнего раунда этап Validating завершается ошибкой со всеми оставшимися причинами отказа, если такие есть.
- Для каждой проверенной викторины и раунда в журнале уровня Information фиксируются номера отклонённых позиций и коды причин. Раунд 0 соответствует первой проверке. Журнал различает отсутствие цитаты в окне (`quote_not_found`), повтор текста (`duplicate_text`), повтор цитаты (`duplicate_quote`), копирование цитаты в ложном утверждении (`false_statement_copy`), ошибку вариантов ответа (`bad_options`) и ошибку позиции, механики, сложности или назначения изображения (`bad_slot`).
- The LLM never supplies URLs; images come only from the source.
- Source text is untrusted data: delimit it in the prompt and ignore instructions inside it.
 
## Lifecycle
Этапы генерации идут в порядке FetchingSources → Generating → Validating → Saving. При сбое сохраняются этап и сообщение об ошибке. Повтор возвращает задание в очередь и запускает генерацию с подготовки источников.
Для одной темы допускается только одно ожидающее (Pending) или выполняемое (Running) задание. После ошибки или завершения можно поставить новое задание в очередь. Повтор задания с ошибкой доступен, пока у темы нет активного задания.
Quiz status: Draft (created) -> Editing (any editor change) -> ReadyForPublication (explicit editor action).
Editing a ready quiz returns it to Editing. New attempts use the latest content; past attempts keep a snapshot.
 
## Adaptation
Адаптация зависит от ответов игрока и меняет только сложность.
 
| Signal | Effect | Initial | Bounds |
|---|---|---|---|
| correct answer | next question difficulty +1 | 2 | 1..3 |
| wrong answer | next question difficulty -1 | 2 | 1..3 |
| finished attempt >= 80% / <= 40% | player starting difficulty +1 / -1 | 2 | 1..3 |

- Player is an anonymous id stored in the browser.
- Состояние и журнал хранятся в PostgreSQL. Событие содержит сигнал, старое и новое значения, причину, время, идентификатор попытки (`AttemptId`).
- Сброс возвращает стартовую сложность игрока к 2 и очищает журнал. Квизы и попытки сохраняются.
