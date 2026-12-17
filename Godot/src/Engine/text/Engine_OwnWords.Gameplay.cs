namespace Refii.Text;

/// <summary>
/// THE GAMEPLAY PAGE'S AND THE ACHIEVEMENT LIST'S NEW WORDS (9B-6a AAA-36): the focus pause, the
/// screenshot key and its HUD row, the unlock notice, and the achievements page's filter, order and
/// spoiler rows, in every culture <see cref="Cultures"/> states. Shared by every title; added to
/// <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The gameplay and achievement-list words, added to <paramref name="table"/>.</summary>
	private static Table WithGameplayWords(Table table) => table
		.Add("REFII_GAMEPLAY", "Gameplay", "Jeu", "Spielablauf", "Gioco", "Juego", "Игровой процесс", "Rozgrywka",
			"Hratelnost", "Játékmenet", "ゲームプレイ", "게임플레이", "遊戲")
		.Add("REFII_SET_PAUSE_ON_FOCUS_LOSS", "Pause When Unfocused", "Pause hors du jeu", "Pause bei Fokusverlust",
			"Pausa fuori dal gioco", "Pausa al perder el foco", "Пауза вне окна", "Pauza po utracie fokusu",
			"Pozastavit mimo okno", "Szünet fókuszvesztéskor", "非アクティブ時に一時停止", "포커스를 잃으면 일시 정지", "失去焦點時暫停")
		.Add("REFII_SET_PAUSE_ON_FOCUS_LOSS_DESC",
			"Pauses the game when you switch to another window. Only in a single-player game played offline; co-op never pauses.",
			"Met le jeu en pause quand vous passez à une autre fenêtre. Seulement en solo hors ligne ; la coopération n'est jamais mise en pause.",
			"Pausiert das Spiel, wenn Sie zu einem anderen Fenster wechseln. Nur offline im Einzelspieler; Koop wird nie pausiert.",
			"Mette in pausa il gioco quando passi a un'altra finestra. Solo in giocatore singolo offline; la cooperativa non va mai in pausa.",
			"Pausa el juego al cambiar a otra ventana. Solo en una partida individual sin conexión; el cooperativo nunca se pausa.",
			"Ставит игру на паузу при переходе в другое окно. Только в одиночной игре без сети; совместная игра не прерывается.",
			"Wstrzymuje grę po przejściu do innego okna. Tylko w grze jednoosobowej offline; kooperacja nigdy nie jest wstrzymywana.",
			"Pozastaví hru, když přepnete do jiného okna. Jen ve hře pro jednoho hráče offline; kooperace se nikdy nepozastaví.",
			"Szünetelteti a játékot, ha másik ablakra vált. Csak offline egyjátékos módban; a kooperatív játék sosem áll meg.",
			"別のウィンドウに切り替えるとゲームを一時停止します。オフラインのシングルプレイのみで、協力プレイでは停止しません。",
			"다른 창으로 전환하면 게임을 일시 정지합니다. 오프라인 싱글 플레이에서만 작동하며 협동 플레이는 멈추지 않습니다.",
			"切換到其他視窗時暫停遊戲。僅限離線單人遊戲；合作模式不會暫停。")
		.Add("REFII_SET_SCREENSHOT_HIDE_HUD", "Screenshots Without HUD", "Captures sans interface", "Screenshots ohne HUD",
			"Screenshot senza HUD", "Capturas sin HUD", "Снимки без интерфейса", "Zrzuty ekranu bez HUD",
			"Snímky obrazovky bez HUD", "Képernyőképek HUD nélkül", "HUDなしでスクリーンショット", "HUD 없이 스크린샷", "螢幕截圖不含介面")
		.Add("REFII_SET_SCREENSHOT_HIDE_HUD_DESC",
			"Hides the HUD and menus in screenshots taken with the Screenshot key (F12).",
			"Masque l'interface et les menus sur les captures prises avec la touche Capture d'écran (F12).",
			"Blendet HUD und Menüs auf Screenshots aus, die mit der Screenshot-Taste (F12) aufgenommen werden.",
			"Nasconde HUD e menu negli screenshot scattati con il tasto Screenshot (F12).",
			"Oculta el HUD y los menús en las capturas hechas con la tecla Captura (F12).",
			"Скрывает интерфейс и меню на снимках, сделанных клавишей снимка экрана (F12).",
			"Ukrywa HUD i menu na zrzutach ekranu robionych klawiszem zrzutu (F12).",
			"Skryje HUD a nabídky na snímcích pořízených klávesou pro snímek obrazovky (F12).",
			"Elrejti a HUD-ot és a menüket a képernyőkép gombbal (F12) készült képekről.",
			"スクリーンショットキー（F12）で撮った画像からHUDとメニューを隠します。",
			"스크린샷 키(F12)로 찍은 이미지에서 HUD와 메뉴를 숨깁니다.",
			"以截圖鍵（F12）拍攝時隱藏介面與選單。")
		.Add("REFII_SET_ACHIEVEMENT_TOAST_MODE", "Achievement Notice", "Avis de succès", "Erfolgsmeldung", "Avviso obiettivi",
			"Aviso de logros", "Уведомление о достижении", "Powiadomienie o osiągnięciu", "Oznámení o úspěchu",
			"Teljesítmény-értesítés", "実績の通知", "도전 과제 알림", "成就通知")
		.Add("REFII_SET_ACHIEVEMENT_TOAST_MODE_DESC",
			"What an unlock shows: the notice and a chime, the notice alone, or nothing. Unlocks are always kept on the Achievements page.",
			"Ce que montre un déblocage : l'avis et un carillon, l'avis seul, ou rien. Les succès restent toujours sur la page Succès.",
			"Was eine Freischaltung zeigt: Meldung und Klang, nur die Meldung oder nichts. Erfolge bleiben immer auf der Erfolgsseite.",
			"Cosa mostra uno sblocco: l'avviso e un suono, solo l'avviso o niente. Gli sblocchi restano sempre nella pagina Obiettivi.",
			"Lo que muestra un desbloqueo: el aviso y un sonido, solo el aviso o nada. Los logros siempre quedan en la página Logros.",
			"Что показывает получение: уведомление со звуком, только уведомление или ничего. Достижения всегда остаются на их странице.",
			"Co pokazuje odblokowanie: powiadomienie z dźwiękiem, samo powiadomienie lub nic. Osiągnięcia zawsze zostają na ich stronie.",
			"Co ukáže odemčení: oznámení se zvukem, jen oznámení, nebo nic. Úspěchy vždy zůstanou na stránce Úspěchy.",
			"Mit mutat a feloldás: értesítést hanggal, csak értesítést, vagy semmit. A teljesítmények mindig megmaradnak az oldalukon.",
			"解除時の表示：通知とチャイム、通知のみ、または何も表示しません。実績は常に実績ページに残ります。",
			"해제 시 표시: 알림과 효과음, 알림만, 또는 표시 안 함. 도전 과제는 항상 도전 과제 페이지에 남습니다.",
			"解鎖時的顯示：通知與提示音、僅通知，或不顯示。成就一律保留在成就頁面。")
		.Add("REFII_SET_ACHIEVEMENT_TOAST_MODE_FULL", "Notice and chime", "Avis et carillon", "Meldung und Klang", "Avviso e suono",
			"Aviso y sonido", "Уведомление и звук", "Powiadomienie i dźwięk", "Oznámení a zvuk", "Értesítés és hang",
			"通知とチャイム", "알림과 효과음", "通知與提示音")
		.Add("REFII_SET_ACHIEVEMENT_TOAST_MODE_SILENT", "Notice only", "Avis seul", "Nur Meldung", "Solo avviso", "Solo aviso",
			"Только уведомление", "Tylko powiadomienie", "Jen oznámení", "Csak értesítés", "通知のみ", "알림만", "僅通知")
		.Add("REFII_SET_ACHIEVEMENT_TOAST_MODE_OFF", "Off", "Désactivé", "Aus", "Disattivato", "Desactivado", "Выкл.",
			"Wyłączone", "Vypnuto", "Ki", "オフ", "끔", "關閉")
		.Add("REFII_SET_AUTO_REPAIR_PROPERTIES", "Repair Buildings Automatically", "Réparer les bâtiments automatiquement",
			"Gebäude automatisch reparieren", "Ripara edifici automaticamente", "Reparar edificios automáticamente",
			"Автоматический ремонт зданий", "Automatyczna naprawa budynków", "Automaticky opravovat budovy",
			"Épületek automatikus javítása", "建物を自動で修理", "건물 자동 수리", "自動修繕建築")
		.Add("REFII_SET_AUTO_REPAIR_PROPERTIES_DESC",
			"Repairs your worn buildings for you, cheapest first while your gold lasts, as the map's Repair All does.",
			"Répare vos bâtiments abîmés, les moins chers d'abord tant que votre or suffit, comme Tout réparer sur la carte.",
			"Repariert Ihre abgenutzten Gebäude, die günstigsten zuerst, solange Ihr Gold reicht, wie Alle reparieren auf der Karte.",
			"Ripara gli edifici usurati, prima i più economici finché l'oro basta, come Ripara tutto sulla mappa.",
			"Repara tus edificios deteriorados, primero los más baratos mientras te quede oro, como Reparar todo en el mapa.",
			"Чинит ваши обветшавшие здания, начиная с самых дешёвых, пока хватает золота, как «Починить всё» на карте.",
			"Naprawia zniszczone budynki, od najtańszych, póki starcza złota, jak Napraw wszystko na mapie.",
			"Opraví vaše opotřebované budovy, nejlevnější první, dokud vystačí zlaťáky, jako Opravit vše na mapě.",
			"Megjavítja a kopott épületeit, a legolcsóbbal kezdve, amíg az arany kitart, mint a térkép Mindet javít sora.",
			"傷んだ建物を安い順に、ゴールドが続く限り修理します。地図の「すべて修理」と同じです。",
			"낡은 건물을 저렴한 순서로 골드가 허락하는 만큼 수리합니다. 지도의 모두 수리와 같습니다.",
			"依照費用由低到高，在金幣足夠時修繕破損的建築，與地圖的全部修繕相同。")
		.Add("REFII_SET_WORLD_MAP_PICTURE_FIRST", "World Map Opens on the Picture", "La carte s'ouvre sur l'illustration",
			"Weltkarte öffnet mit dem Bild", "La mappa si apre sull'immagine", "El mapa se abre en la ilustración",
			"Карта открывается с рисунка", "Mapa otwiera się na rysunku", "Mapa se otevře na obrázku",
			"A térkép a képpel nyílik", "地図を絵で開く", "지도를 그림으로 열기", "世界地圖以圖畫開啟")
		.Add("REFII_SET_WORLD_MAP_PICTURE_FIRST_DESC",
			"Opens Quests/Maps straight onto the full-screen map of Albion. Off, it opens on the plain lists; the Map row still opens the map.",
			"Ouvre Quêtes/Cartes directement sur la carte d'Albion en plein écran. Désactivé, elle s'ouvre sur les listes ; la ligne Carte ouvre toujours la carte.",
			"Öffnet Aufträge/Karten direkt mit der Vollbildkarte von Albion. Ausgeschaltet öffnen sich die Listen; die Zeile „Karte“ öffnet die Karte weiterhin.",
			"Apre Missioni/Mappe direttamente sulla mappa di Albion a schermo intero. Se disattivato, apre gli elenchi; la riga Mappa apre comunque la mappa.",
			"Abre Misiones/Mapas directamente en el mapa de Albion a pantalla completa. Desactivado, abre las listas; la fila Mapa sigue abriendo el mapa.",
			"Открывает «Задания и карты» сразу на полноэкранной карте Альбиона. Выкл.: открываются списки; строка «Карта» по-прежнему открывает карту.",
			"Otwiera Zadania/Mapy od razu na pełnoekranowej mapie Albionu. Wyłączone: otwiera listy; wiersz Mapa nadal otwiera mapę.",
			"Otevře Úkoly/Mapy rovnou na celoobrazovkové mapě Albionu. Vypnuto: otevře seznamy; řádek Mapa mapu stále otevře.",
			"A Küldetések/Térképek közvetlenül az Albion teljes képernyős térképére nyílik. Kikapcsolva a listákkal; a Térkép sor továbbra is megnyitja a térképet.",
			"クエスト/地図を、アルビオンの全画面地図でそのまま開きます。オフならリストで開き、「地図」の行からは引き続き地図を開けます。",
			"퀘스트/지도를 알비온 전체 화면 지도로 바로 엽니다. 끄면 목록으로 열리며, 지도 행으로 지도를 열 수 있습니다.",
			"直接以全螢幕亞比恩地圖開啟任務/地圖。關閉時開啟一般清單，「地圖」列仍可開啟地圖。")
		.Add("REFII_CONTROLS_KEY_SCREENSHOT", "Screenshot", "Capture d'écran", "Screenshot", "Screenshot", "Captura de pantalla",
			"Снимок экрана", "Zrzut ekranu", "Snímek obrazovky", "Képernyőkép", "スクリーンショット", "스크린샷", "螢幕截圖")
		// The achievements page's filter, order and spoiler rows.
		.Add("REFII_ACH_SHOW_LABEL", "Show: {0}", "Afficher : {0}", "Zeigen: {0}", "Mostra: {0}", "Mostrar: {0}", "Показать: {0}",
			"Pokaż: {0}", "Zobrazit: {0}", "Megjelenítés: {0}", "表示：{0}", "표시: {0}", "顯示：{0}")
		.Add("REFII_ACH_SHOW_ALL", "All", "Tous", "Alle", "Tutti", "Todos", "Все", "Wszystkie", "Vše", "Mind", "すべて", "전체", "全部")
		.Add("REFII_ACH_SHOW_UNLOCKED", "Unlocked", "Débloqués", "Freigeschaltet", "Sbloccati", "Desbloqueados", "Полученные",
			"Odblokowane", "Odemčené", "Feloldott", "解除済み", "해제됨", "已解鎖")
		.Add("REFII_ACH_SHOW_LOCKED", "Locked", "Verrouillés", "Gesperrt", "Bloccati", "Bloqueados", "Не полученные",
			"Zablokowane", "Zamčené", "Zárolt", "未解除", "잠김", "未解鎖")
		.Add("REFII_ACH_SORT_LABEL", "Order: {0}", "Ordre : {0}", "Reihenfolge: {0}", "Ordine: {0}", "Orden: {0}", "Порядок: {0}",
			"Kolejność: {0}", "Pořadí: {0}", "Sorrend: {0}", "並び順：{0}", "정렬: {0}", "排序：{0}")
		.Add("REFII_ACH_SORT_TITLE", "Game order", "Ordre du jeu", "Spielreihenfolge", "Ordine del gioco", "Orden del juego",
			"Как в игре", "Kolejność gry", "Pořadí hry", "Játék sorrendje", "ゲームの順", "게임 순서", "遊戲順序")
		.Add("REFII_ACH_SORT_NAME", "Name", "Nom", "Name", "Nome", "Nombre", "Название", "Nazwa", "Název", "Név", "名前", "이름", "名稱")
		.Add("REFII_ACH_SORT_GAMERSCORE", "Gamerscore", "Score", "Gamerscore", "Punteggio", "Puntuación", "Очки", "Punkty",
			"Body", "Pontszám", "ゲーマースコア", "게이머 점수", "玩家分數")
		.Add("REFII_ACH_SORT_RECENT", "Recently unlocked", "Récemment débloqués", "Zuletzt freigeschaltet", "Sbloccati di recente",
			"Desbloqueados recientemente", "Недавно полученные", "Ostatnio odblokowane", "Nedávno odemčené", "Nemrég feloldott",
			"最近解除", "최근 해제", "最近解鎖")
		.Add("REFII_ACH_SPOILERS_LABEL", "Secret achievements: {0}", "Succès secrets : {0}", "Geheime Erfolge: {0}",
			"Obiettivi segreti: {0}", "Logros secretos: {0}", "Секретные достижения: {0}", "Tajne osiągnięcia: {0}",
			"Tajné úspěchy: {0}", "Titkos teljesítmények: {0}", "シークレット実績：{0}", "비밀 도전 과제: {0}", "秘密成就：{0}")
		.Add("REFII_ACH_SPOILERS_HIDDEN", "Hidden", "Masqués", "Verborgen", "Nascosti", "Ocultos", "Скрыты", "Ukryte",
			"Skryté", "Rejtett", "非表示", "숨김", "隱藏")
		.Add("REFII_ACH_SPOILERS_SHOWN", "Shown", "Affichés", "Sichtbar", "Visibili", "Visibles", "Показаны", "Widoczne",
			"Zobrazené", "Látható", "表示", "표시", "顯示")
		.Add("REFII_ACH_SECRET", "Secret achievement", "Succès secret", "Geheimer Erfolg", "Obiettivo segreto", "Logro secreto",
			"Секретное достижение", "Tajne osiągnięcie", "Tajný úspěch", "Titkos teljesítmény", "シークレット実績", "비밀 도전 과제", "秘密成就")
		.Add("REFII_ACH_SECRET_DESC", "Keep playing to unlock this achievement and find out what it is.",
			"Continuez à jouer pour débloquer ce succès et découvrir ce qu'il est.",
			"Spielen Sie weiter, um diesen Erfolg freizuschalten und herauszufinden, was er ist.",
			"Continua a giocare per sbloccare questo obiettivo e scoprire di cosa si tratta.",
			"Sigue jugando para desbloquear este logro y descubrir de qué se trata.",
			"Продолжайте играть, чтобы получить это достижение и узнать, что это.",
			"Graj dalej, aby odblokować to osiągnięcie i dowiedzieć się, czym jest.",
			"Hrajte dál, abyste tento úspěch odemkli a zjistili, co to je.",
			"Játsszon tovább, hogy feloldja ezt a teljesítményt, és megtudja, mi az.",
			"プレイを続けてこの実績を解除し、内容を確かめましょう。",
			"계속 플레이하여 이 도전 과제를 해제하고 무엇인지 알아보세요.",
			"繼續遊玩以解鎖此成就並揭曉內容。");
}
