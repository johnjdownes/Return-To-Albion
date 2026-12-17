namespace Refii.Text;

/// <summary>
/// THE PICTURE WORLD MAP'S WORDS: the name of its list row, the prompt line under the map (open, close, choose, back, each led by its button's inline icon tag), and the info panel's lines (economy, buildings owned, the collectibles still
/// to find, where the hero stands, and the badge lines: quest, repair, family), in every culture <see cref="Cultures"/> states. Shared by
/// every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The picture world map's words, added to <paramref name="table"/>.</summary>
	private static Table WithWorldMapWords(Table table) => table
		.Add("REFII_F2_MAP_PICTURE", "Map", "Carte", "Karte", "Mappa", "Mapa", "Карта", "Mapa", "Mapa", "Térkép",
			"地図", "지도", "地圖")
		.Add("REFII_WORLDMAP_PROPERTY", "{0} owned · value {1} · rent {2}", "{0} possédés · valeur {1} · loyer {2}",
			"{0} im Besitz · Wert {1} · Miete {2}", "{0} posseduti · valore {1} · affitto {2}",
			"{0} en propiedad · valor {1} · alquiler {2}", "Во владении: {0} · стоимость {1} · аренда {2}",
			"Posiadane: {0} · wartość {1} · czynsz {2}", "Vlastněno: {0} · hodnota {1} · nájem {2}",
			"Birtokolt: {0} · érték {1} · bérleti díj {2}", "所有 {0} · 価値 {1} · 家賃 {2}",
			"소유 {0} · 가치 {1} · 임대료 {2}", "擁有 {0} · 價值 {1} · 租金 {2}")
		.Add("REFII_WORLDMAP_PROPERTY_RENT", "{0} owned · rent {1}", "{0} possédés · loyer {1}",
			"{0} im Besitz · Miete {1}", "{0} posseduti · affitto {1}",
			"{0} en propiedad · alquiler {1}", "Во владении: {0} · аренда {1}",
			"Posiadane: {0} · czynsz {1}", "Vlastněno: {0} · nájem {1}",
			"Birtokolt: {0} · bérleti díj {1}", "所有 {0} · 家賃 {1}",
			"소유 {0} · 임대료 {1}", "擁有 {0} · 租金 {1}")
		.Add("REFII_WORLDMAP_PROPERTY_REPAIR", "Needing repair: {0} ({1})", "À réparer : {0} ({1})",
			"Reparaturbedürftig: {0} ({1})", "Da riparare: {0} ({1})", "Necesitan reparación: {0} ({1})",
			"Требуют ремонта: {0} ({1})", "Do naprawy: {0} ({1})", "K opravě: {0} ({1})",
			"Javításra szorul: {0} ({1})", "要修理: {0} ({1})", "수리 필요: {0} ({1})", "需修繕：{0} ({1})")
		.Add("REFII_WORLDMAP_ECONOMY", "Economy {0}/5", "Économie {0}/5", "Wirtschaft {0}/5", "Economia {0}/5",
			"Economía {0}/5", "Экономика {0}/5", "Gospodarka {0}/5", "Ekonomika {0}/5", "Gazdaság {0}/5",
			"経済 {0}/5", "경제 {0}/5", "經濟 {0}/5")
		.Add("REFII_WORLDMAP_BUILDINGS", "Buildings owned: {0}", "Bâtiments possédés : {0}",
			"Gebäude im Besitz: {0}", "Edifici posseduti: {0}", "Edificios en propiedad: {0}",
			"Принадлежащие здания: {0}", "Posiadane budynki: {0}", "Vlastněné budovy: {0}",
			"Birtokolt épületek: {0}", "所有する建物: {0}", "소유한 건물: {0}", "擁有的建築：{0}")
		.Add("REFII_WORLDMAP_SILVER_KEYS", "Silver keys {0}/{1}", "Clés d'argent {0}/{1}", "Silberschlüssel {0}/{1}",
			"Chiavi d'argento {0}/{1}", "Llaves de plata {0}/{1}", "Серебряные ключи {0}/{1}",
			"Srebrne klucze {0}/{1}", "Stříbrné klíče {0}/{1}", "Ezüstkulcsok {0}/{1}", "銀の鍵 {0}/{1}",
			"은 열쇠 {0}/{1}", "銀鑰匙 {0}/{1}")
		.Add("REFII_WORLDMAP_GARGOYLES", "Gargoyles {0}/{1}", "Gargouilles {0}/{1}", "Wasserspeier {0}/{1}",
			"Gargoyle {0}/{1}", "Gárgolas {0}/{1}", "Гаргульи {0}/{1}", "Gargulce {0}/{1}", "Chrliče {0}/{1}",
			"Vízköpők {0}/{1}", "ガーゴイル {0}/{1}", "가고일 {0}/{1}", "石像鬼 {0}/{1}")
		.Add("REFII_WORLDMAP_CHESTS", "Chests {0}/{1}", "Coffres {0}/{1}", "Truhen {0}/{1}", "Forzieri {0}/{1}",
			"Cofres {0}/{1}", "Сундуки {0}/{1}", "Skrzynie {0}/{1}", "Truhly {0}/{1}", "Ládák {0}/{1}",
			"宝箱 {0}/{1}", "상자 {0}/{1}", "寶箱 {0}/{1}")
		.Add("REFII_WORLDMAP_DIG_SPOTS", "Dig spots {0}/{1}", "Lieux de fouille {0}/{1}", "Grabstellen {0}/{1}",
			"Punti di scavo {0}/{1}", "Puntos de excavación {0}/{1}", "Места раскопок {0}/{1}",
			"Miejsca wykopalisk {0}/{1}", "Místa k vykopání {0}/{1}", "Ásási helyek {0}/{1}",
			"発掘地点 {0}/{1}", "발굴 지점 {0}/{1}", "挖掘點 {0}/{1}")
		.Add("REFII_WORLDMAP_DIVE_SPOTS", "Dive spots {0}/{1}", "Sites de plongée {0}/{1}", "Tauchstellen {0}/{1}",
			"Punti di immersione {0}/{1}", "Puntos de buceo {0}/{1}", "Места для ныряния {0}/{1}",
			"Miejsca nurkowania {0}/{1}", "Místa k potápění {0}/{1}", "Merülőhelyek {0}/{1}",
			"ダイブ地点 {0}/{1}", "다이빙 지점 {0}/{1}", "潛水點 {0}/{1}")
		.Add("REFII_WORLDMAP_OPEN", "<a_img> Open map", "<a_img> Ouvrir la carte", "<a_img> Karte öffnen", "<a_img> Apri la mappa", "<a_img> Abrir mapa",
			"<a_img> Открыть карту", "<a_img> Otwórz mapę", "<a_img> Otevřít mapu", "<a_img> Térkép megnyitása", "<a_img> 地図を開く", "<a_img> 지도 열기",
			"<a_img> 開啟地圖")
		.Add("REFII_WORLDMAP_CLOSE", "<b_img> Close", "<b_img> Fermer", "<b_img> Schließen", "<b_img> Chiudi", "<b_img> Cerrar", "<b_img> Закрыть",
			"<b_img> Zamknij", "<b_img> Zavřít", "<b_img> Bezárás", "<b_img> 閉じる", "<b_img> 닫기", "<b_img> 關閉")
		.Add("REFII_WORLDMAP_CHOOSE", "<a_img> Choose", "<a_img> Choisir", "<a_img> Auswählen", "<a_img> Scegli", "<a_img> Elegir", "<a_img> Выбрать",
			"<a_img> Wybierz", "<a_img> Vybrat", "<a_img> Kiválasztás", "<a_img> 選択", "<a_img> 선택", "<a_img> 選擇")
		.Add("REFII_WORLDMAP_BACK", "<b_img> Back", "<b_img> Retour", "<b_img> Zurück", "<b_img> Indietro", "<b_img> Atrás", "<b_img> Назад",
			"<b_img> Wstecz", "<b_img> Zpět", "<b_img> Vissza", "<b_img> 戻る", "<b_img> 뒤로", "<b_img> 返回")
		.Add("REFII_WORLDMAP_TRAVEL", "<a_img> Travel", "<a_img> Voyager", "<a_img> Reisen", "<a_img> Viaggia", "<a_img> Viajar",
			"<a_img> Путешествовать", "<a_img> Podróżuj", "<a_img> Cestovat", "<a_img> Utazás", "<a_img> 移動", "<a_img> 이동", "<a_img> 前往")
		.Add("REFII_WORLDMAP_CANNOT_TRAVEL", "Cannot fast travel now", "Voyage rapide impossible pour le moment",
			"Schnellreise gerade nicht möglich", "Viaggio rapido non disponibile ora",
			"No puedes viajar rápido ahora", "Сейчас быстрое перемещение недоступно",
			"Szybka podróż jest teraz niemożliwa", "Rychlé cestování teď není možné",
			"Most nem lehet gyorsutazni", "今は高速移動できません", "지금은 빠른 이동을 할 수 없습니다",
			"目前無法快速旅行")
		.Add("REFII_WORLDMAP_NOT_VISITED", "Not yet visited", "Pas encore visitée", "Noch nicht besucht",
			"Non ancora visitata", "Aún no visitada", "Ещё не посещено", "Jeszcze nie odwiedzono",
			"Zatím nenavštíveno", "Még nem látogatott", "未訪問", "아직 방문하지 않음", "尚未造訪")
		.Add("REFII_WORLDMAP_HERE", "You are here", "Vous êtes ici", "Du bist hier", "Sei qui", "Estás aquí",
			"Вы здесь", "Jesteś tutaj", "Jsi tady", "Itt vagy", "現在地", "현재 위치", "目前位置")
		.Add("REFII_WORLDMAP_BADGE_QUEST", "Quest here", "Quête ici", "Quest hier", "Missione qui", "Misión aquí",
			"Здесь есть задание", "Zadanie tutaj", "Úkol zde", "Küldetés itt", "ここにクエストあり", "이곳에 퀘스트 있음",
			"此處有任務")
		.Add("REFII_WORLDMAP_BADGE_QUESTS", "Quests here: {0}", "Quêtes ici : {0}", "Quests hier: {0}",
			"Missioni qui: {0}", "Misiones aquí: {0}", "Заданий здесь: {0}", "Zadania tutaj: {0}", "Úkoly zde: {0}",
			"Küldetések itt: {0}", "ここのクエスト: {0}", "이곳의 퀘스트: {0}", "此處的任務：{0}")
		.Add("REFII_WORLDMAP_BADGE_REPAIR", "Property needs repair", "Une propriété nécessite des réparations",
			"Ein Besitz braucht Reparatur", "Una proprietà necessita di riparazioni", "Una propiedad necesita reparación",
			"Недвижимость требует ремонта", "Nieruchomość wymaga naprawy", "Nemovitost vyžaduje opravu",
			"Egy ingatlan javításra szorul", "修理が必要な物件あり", "수리가 필요한 부동산 있음", "有房產需要修繕")
		.Add("REFII_WORLDMAP_BADGE_FAMILY", "Your family lives here", "Votre famille vit ici",
			"Deine Familie lebt hier", "La tua famiglia vive qui", "Tu familia vive aquí", "Здесь живёт ваша семья",
			"Twoja rodzina mieszka tutaj", "Vaše rodina žije zde", "A családod itt él", "あなたの家族はここに住んでいます",
			"가족이 이곳에 살고 있습니다", "你的家人住在這裡");
}
