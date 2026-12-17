namespace Refii.Text;

/// <summary>
/// THE PICTURE WORLD MAP'S WORDS: the name of its list row, the prompt line under the map (open, close, choose, back), and the info panel's lines (economy, buildings owned, the collectibles still
/// to find, the travel line, where the hero stands), in every culture <see cref="Cultures"/> states. Shared by
/// every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The picture world map's words, added to <paramref name="table"/>.</summary>
	private static Table WithWorldMapWords(Table table) => table
		.Add("REFII_F2_MAP_PICTURE", "Map", "Carte", "Karte", "Mappa", "Mapa", "Карта", "Mapa", "Mapa", "Térkép",
			"地図", "지도", "地圖")
		.Add("REFII_MENUBOX_BACK", "Back", "Retour", "Zurück", "Indietro", "Atrás", "Назад", "Wstecz", "Zpět",
			"Vissza", "戻る", "뒤로", "返回")
		.Add("REFII_WORLDMAP_PROPERTY", "{0} owned · value {1} · rent {2}", "{0} possédés · valeur {1} · loyer {2}",
			"{0} im Besitz · Wert {1} · Miete {2}", "{0} posseduti · valore {1} · affitto {2}",
			"{0} en propiedad · valor {1} · alquiler {2}", "Во владении: {0} · стоимость {1} · аренда {2}",
			"Posiadane: {0} · wartość {1} · czynsz {2}", "Vlastněno: {0} · hodnota {1} · nájem {2}",
			"Birtokolt: {0} · érték {1} · bérleti díj {2}", "所有 {0} · 価値 {1} · 家賃 {2}",
			"소유 {0} · 가치 {1} · 임대료 {2}", "擁有 {0} · 價值 {1} · 租金 {2}")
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
		.Add("REFII_WORLDMAP_OPEN", "A  Open map", "A  Ouvrir la carte", "A  Karte öffnen", "A  Apri la mappa", "A  Abrir mapa",
			"A  Открыть карту", "A  Otwórz mapę", "A  Otevřít mapu", "A  Térkép megnyitása", "A  地図を開く", "A  지도 열기",
			"A  開啟地圖")
		.Add("REFII_WORLDMAP_CLOSE", "B  Close", "B  Fermer", "B  Schließen", "B  Chiudi", "B  Cerrar", "B  Закрыть",
			"B  Zamknij", "B  Zavřít", "B  Bezárás", "B  閉じる", "B  닫기", "B  關閉")
		.Add("REFII_WORLDMAP_CHOOSE", "A  Choose", "A  Choisir", "A  Auswählen", "A  Scegli", "A  Elegir", "A  Выбрать",
			"A  Wybierz", "A  Vybrat", "A  Kiválasztás", "A  選択", "A  선택", "A  選擇")
		.Add("REFII_WORLDMAP_BACK", "B  Back", "B  Retour", "B  Zurück", "B  Indietro", "B  Atrás", "B  Назад",
			"B  Wstecz", "B  Zpět", "B  Vissza", "B  戻る", "B  뒤로", "B  返回")
		.Add("REFII_WORLDMAP_TRAVEL", "A  Travel", "A  Voyager", "A  Reisen", "A  Viaggia", "A  Viajar",
			"A  Путешествовать", "A  Podróżuj", "A  Cestovat", "A  Utazás", "A  移動", "A  이동", "A  前往")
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
			"Вы здесь", "Jesteś tutaj", "Jsi tady", "Itt vagy", "現在地", "현재 위치", "目前位置");
}
