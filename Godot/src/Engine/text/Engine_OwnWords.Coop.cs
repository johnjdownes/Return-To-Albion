namespace Refii.Text;

/// <summary>
/// THE CO-OP EXTRAS' WORDS (9B-6b AAA-41): the connection badge, join codes, the rejoin offer, text
/// chat and blocking, on the Multiplayer page, in every culture <see cref="Cultures"/> states. Shared
/// by every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The co-op words, added to <paramref name="table"/>.</summary>
	private static Table WithCoopWords(Table table) => table
		// THE CONNECTION BADGE
		.Add("REFII_MP_LINK_LINE", "Connection: {0} ms, {1} ({2})", "Connexion : {0} ms, {1} ({2})",
			"Verbindung: {0} ms, {1} ({2})", "Connessione: {0} ms, {1} ({2})", "Conexión: {0} ms, {1} ({2})",
			"Связь: {0} мс, {1} ({2})", "Połączenie: {0} ms, {1} ({2})", "Spojení: {0} ms, {1} ({2})",
			"Kapcsolat: {0} ms, {1} ({2})", "接続: {0} ms、{1}（{2}）", "연결: {0}ms, {1} ({2})", "連線：{0} 毫秒，{1}（{2}）")
		.Add("REFII_MP_LINK_LINE_NO_PING", "Connection: {0} ({1})", "Connexion : {0} ({1})", "Verbindung: {0} ({1})",
			"Connessione: {0} ({1})", "Conexión: {0} ({1})", "Связь: {0} ({1})", "Połączenie: {0} ({1})",
			"Spojení: {0} ({1})", "Kapcsolat: {0} ({1})", "接続: {0}（{1}）", "연결: {0} ({1})", "連線：{0}（{1}）")
		.Add("REFII_MP_LINK_DIRECT", "direct", "directe", "direkt", "diretta", "directa", "напрямую", "bezpośrednie",
			"přímé", "közvetlen", "直接", "직접", "直接")
		.Add("REFII_MP_LINK_RELAYED", "relayed", "relayée", "über Relay", "tramite relay", "por relé", "через ретранслятор",
			"przez przekaźnik", "přes relé", "továbbítva", "中継", "릴레이", "中繼")
		.Add("REFII_MP_LINK_GOOD", "good", "bonne", "gut", "buona", "buena", "хорошая", "dobre", "dobré", "jó", "良好", "좋음", "良好")
		.Add("REFII_MP_LINK_FAIR", "fair", "correcte", "mittel", "discreta", "aceptable", "средняя", "średnie", "průměrné",
			"közepes", "普通", "보통", "普通")
		.Add("REFII_MP_LINK_POOR", "poor", "faible", "schwach", "scarsa", "mala", "плохая", "słabe", "slabé", "gyenge",
			"不安定", "나쁨", "不佳")
		.Add("REFII_MP_LINK_MEASURING", "measuring", "mesure en cours", "wird gemessen", "misurazione", "midiendo",
			"измеряется", "pomiar", "měří se", "mérés", "測定中", "측정 중", "測量中")
		.Add("REFII_MP_LINK_CONNECTING", "Connection: connecting…", "Connexion : en cours…", "Verbindung: wird aufgebaut…",
			"Connessione: in corso…", "Conexión: conectando…", "Связь: подключение…", "Połączenie: łączenie…",
			"Spojení: připojování…", "Kapcsolat: csatlakozás…", "接続: 接続中…", "연결: 연결 중…", "連線：連線中…")
		.Add("REFII_MP_LINK_LOST", "Connection: lost", "Connexion : perdue", "Verbindung: verloren", "Connessione: persa",
			"Conexión: perdida", "Связь: потеряна", "Połączenie: utracone", "Spojení: ztraceno", "Kapcsolat: megszakadt",
			"接続: 切断", "연결: 끊김", "連線：中斷")
		.Add("REFII_MP_LINK_ABOUT_DIRECT",
			"Your machines are talking to each other directly, the fastest path there is. The number is the round trip in milliseconds: under 80 is good for fighting together.",
			"Vos machines communiquent directement, le chemin le plus rapide. Le nombre est l'aller-retour en millisecondes : sous 80, c'est bon pour combattre ensemble.",
			"Eure Rechner sind direkt verbunden, der schnellste Weg. Die Zahl ist die Umlaufzeit in Millisekunden: unter 80 ist gut für gemeinsame Kämpfe.",
			"Le vostre macchine comunicano direttamente, la via più rapida. Il numero è l'andata e ritorno in millisecondi: sotto 80 va bene per combattere insieme.",
			"Vuestros equipos se comunican directamente, la vía más rápida. El número es la ida y vuelta en milisegundos: por debajo de 80 es bueno para luchar juntos.",
			"Ваши компьютеры связаны напрямую, это самый быстрый путь. Число — время отклика в миллисекундах: меньше 80 хорошо для совместных боёв.",
			"Wasze komputery łączą się bezpośrednio, najszybszą drogą. Liczba to czas w obie strony w milisekundach: poniżej 80 jest dobrze do wspólnej walki.",
			"Vaše počítače spolu mluví přímo, nejrychlejší cestou. Číslo je doba odezvy v milisekundách: pod 80 je dobré pro společný boj.",
			"A gépeitek közvetlenül kapcsolódnak, ez a leggyorsabb út. A szám a válaszidő ezredmásodpercben: 80 alatt jó a közös harchoz.",
			"お互いのPCが直接つながっています。最速の経路です。数値は往復の時間（ミリ秒）で、80未満なら一緒の戦闘に十分です。",
			"두 컴퓨터가 직접 연결되어 있어 가장 빠른 경로입니다. 숫자는 왕복 시간(밀리초)이며 80 미만이면 함께 싸우기에 좋습니다.",
			"雙方電腦直接連線，這是最快的路徑。數字是往返時間（毫秒）：低於 80 適合一起戰鬥。")
		.Add("REFII_MP_LINK_ABOUT_RELAYED",
			"Your machines could not reach each other directly (a router or firewall is in the way), so the game goes through a relay. It works, but hits can land a little late.",
			"Vos machines n'ont pas pu se joindre directement (un routeur ou un pare-feu bloque), la partie passe donc par un relais. Cela marche, mais les coups peuvent arriver un peu tard.",
			"Eure Rechner erreichen sich nicht direkt (ein Router oder eine Firewall ist im Weg), also läuft das Spiel über ein Relay. Es geht, aber Treffer kommen etwas später an.",
			"Le vostre macchine non si raggiungono direttamente (c'è un router o un firewall), quindi il gioco passa da un relay. Funziona, ma i colpi possono arrivare un po' tardi.",
			"Vuestros equipos no pudieron conectarse directamente (hay un router o cortafuegos en medio), así que la partida pasa por un relé. Funciona, pero los golpes pueden llegar algo tarde.",
			"Компьютеры не смогли связаться напрямую (мешает роутер или брандмауэр), поэтому игра идёт через ретранслятор. Это работает, но удары могут доходить с задержкой.",
			"Komputery nie połączyły się bezpośrednio (przeszkadza router lub zapora), więc gra idzie przez przekaźnik. Działa, ale ciosy mogą docierać z opóźnieniem.",
			"Počítače se nespojily přímo (překáží router nebo firewall), proto hra jde přes relé. Funguje to, ale zásahy mohou přijít trochu později.",
			"A gépek nem érték el egymást közvetlenül (útválasztó vagy tűzfal áll útban), ezért a játék továbbítón megy át. Működik, de a találatok kicsit késhetnek.",
			"ルーターやファイアウォールのため直接つながらず、中継を経由しています。遊べますが、攻撃の反映が少し遅れることがあります。",
			"라우터나 방화벽 때문에 직접 연결되지 않아 릴레이를 거칩니다. 플레이는 가능하지만 공격이 조금 늦게 반영될 수 있습니다.",
			"因路由器或防火牆阻擋，雙方無法直接連線，因此經由中繼。可以遊玩，但攻擊判定可能稍有延遲。")
		.Add("REFII_MP_LINK_ABOUT_LOST",
			"The link to your partner has dropped. If it does not come back, a Rejoin row appears here for the joiner.",
			"Le lien avec votre partenaire est coupé. S'il ne revient pas, une ligne Rejoindre apparaît ici pour celui qui a rejoint.",
			"Die Verbindung zum Partner ist abgerissen. Kommt sie nicht zurück, erscheint hier für den Beigetretenen eine Zeile zum erneuten Beitreten.",
			"Il collegamento con il partner è caduto. Se non torna, chi si era unito vedrà qui una riga per rientrare.",
			"Se ha caído la conexión con tu compañero. Si no vuelve, aquí aparecerá una fila para volver a unirse a quien se unió.",
			"Связь с партнёром прервалась. Если она не вернётся, у присоединившегося здесь появится строка для повторного входа.",
			"Połączenie z partnerem zostało zerwane. Jeśli nie wróci, dołączający zobaczy tu wiersz ponownego dołączenia.",
			"Spojení s partnerem spadlo. Pokud se neobnoví, připojený hráč tu uvidí řádek pro opětovné připojení.",
			"Megszakadt a kapcsolat a társaddal. Ha nem áll helyre, a csatlakozónál itt megjelenik az újracsatlakozás sora.",
			"パートナーとの接続が切れました。戻らない場合、参加した側にはここに再参加の項目が表示されます。",
			"파트너와의 연결이 끊어졌습니다. 복구되지 않으면 참가한 쪽에 여기 다시 참가 항목이 나타납니다.",
			"與夥伴的連線已中斷。若未恢復，加入的一方會在此看到重新加入的選項。")
		.Add("REFII_MP_LINK_ABOUT_CONNECTING",
			"Finding a path to your partner. A direct path is tried first, then a relay.",
			"Recherche d'un chemin vers votre partenaire. Un chemin direct est essayé d'abord, puis un relais.",
			"Ein Weg zum Partner wird gesucht. Zuerst direkt, dann über ein Relay.",
			"Ricerca di un percorso verso il partner. Prima diretto, poi tramite relay.",
			"Buscando una ruta hacia tu compañero. Primero directa y después por relé.",
			"Ищем путь к партнёру: сначала напрямую, затем через ретранслятор.",
			"Szukanie drogi do partnera. Najpierw bezpośrednio, potem przez przekaźnik.",
			"Hledá se cesta k partnerovi. Nejprve přímá, pak přes relé.",
			"Útvonal keresése a társhoz. Előbb közvetlen, aztán továbbítón át.",
			"パートナーへの経路を探しています。まず直接、次に中継を試します。",
			"파트너로 가는 경로를 찾는 중입니다. 먼저 직접, 그다음 릴레이를 시도합니다.",
			"正在尋找通往夥伴的路徑。先嘗試直接連線，再嘗試中繼。")
		.Add("REFII_MP_LINK_ABOUT_NONE", "No co-op partner is connected.", "Aucun partenaire de coopération n'est connecté.",
			"Kein Koop-Partner verbunden.", "Nessun partner cooperativo connesso.", "No hay ningún compañero cooperativo conectado.",
			"Партнёр по совместной игре не подключён.", "Nie połączono partnera kooperacji.", "Není připojen žádný spoluhráč.",
			"Nincs csatlakozott kooperatív társ.", "協力プレイのパートナーは接続されていません。", "연결된 협동 파트너가 없습니다.",
			"沒有已連線的合作夥伴。")
		// JOIN CODES
		.Add("REFII_MP_JOINCODE_ROW", "Copy my join code", "Copier mon code de partie", "Meinen Beitrittscode kopieren",
			"Copia il mio codice partita", "Copiar mi código de partida", "Копировать код входа", "Kopiuj mój kod dołączenia",
			"Kopírovat můj kód hry", "Csatlakozási kód másolása", "参加コードをコピー", "참가 코드 복사", "複製我的加入代碼")
		.Add("REFII_MP_JOINCODE_COPY",
			"A copies it to your clipboard. Anyone with this code can join your game while it is open, so share it only with people you want to play with.",
			"A le copie dans votre presse-papiers. Toute personne ayant ce code peut rejoindre votre partie tant qu'elle est ouverte : ne le donnez qu'à vos partenaires.",
			"A kopiert ihn in die Zwischenablage. Wer den Code hat, kann deinem offenen Spiel beitreten, also teile ihn nur mit Leuten, mit denen du spielen willst.",
			"A lo copia negli appunti. Chiunque abbia il codice può unirsi alla tua partita aperta, quindi condividilo solo con chi vuoi giocare.",
			"A lo copia al portapapeles. Cualquiera con este código puede unirse a tu partida abierta, así que compártelo solo con quien quieras jugar.",
			"A копирует его в буфер обмена. Любой с этим кодом может войти в вашу открытую игру, поэтому давайте его только тем, с кем хотите играть.",
			"A kopiuje go do schowka. Każdy z tym kodem może dołączyć do otwartej gry, więc dawaj go tylko osobom, z którymi chcesz grać.",
			"A ho zkopíruje do schránky. Kdo má tento kód, může se připojit k vaší otevřené hře, sdílejte ho jen s těmi, s kým chcete hrát.",
			"Az A a vágólapra másolja. Aki ismeri a kódot, csatlakozhat a nyitott játékodhoz, ezért csak azokkal oszd meg, akikkel játszani akarsz.",
			"Aでクリップボードにコピーします。このコードがあれば誰でも開いているゲームに参加できるので、一緒に遊びたい人にだけ渡してください。",
			"A를 누르면 클립보드에 복사됩니다. 이 코드가 있으면 누구나 열린 게임에 참가할 수 있으니 함께할 사람에게만 공유하세요.",
			"按 A 複製到剪貼簿。任何持有此代碼的人都能加入你開放中的遊戲，請只分享給想一起玩的人。")
		.Add("REFII_MP_JOINCODE_COPIED", "Copied. Paste it to the person you are playing with.",
			"Copié. Collez-le pour la personne avec qui vous jouez.", "Kopiert. Füge ihn für deinen Mitspieler ein.",
			"Copiato. Incollalo per chi gioca con te.", "Copiado. Pégalo para la persona con la que juegas.",
			"Скопировано. Вставьте его для того, с кем играете.", "Skopiowano. Wklej go osobie, z którą grasz.",
			"Zkopírováno. Vložte ho tomu, s kým hrajete.", "Másolva. Illeszd be annak, akivel játszol.",
			"コピーしました。一緒に遊ぶ相手に貼り付けて送ってください。", "복사했습니다. 함께 플레이할 사람에게 붙여 넣어 보내세요.",
			"已複製。貼上給一起玩的人。")
		.Add("REFII_MP_JOINCODE_NONE", "Host a game first: a join code names the game you are hosting.",
			"Hébergez d'abord une partie : un code de partie désigne la partie que vous hébergez.",
			"Erst ein Spiel hosten: Ein Beitrittscode nennt das Spiel, das du hostest.",
			"Prima ospita una partita: il codice indica la partita che ospiti.",
			"Primero aloja una partida: el código indica la partida que alojas.",
			"Сначала создайте игру: код входа указывает на игру, которую вы ведёте.",
			"Najpierw załóż grę: kod dołączenia wskazuje grę, którą prowadzisz.",
			"Nejprve hostujte hru: kód hry označuje hru, kterou hostujete.",
			"Előbb indíts egy játékot: a csatlakozási kód az általad vezetett játékot jelöli.",
			"先にゲームをホストしてください。参加コードはホスト中のゲームを示します。",
			"먼저 게임을 호스트하세요. 참가 코드는 호스트 중인 게임을 가리킵니다.",
			"請先主持遊戲：加入代碼代表你正在主持的遊戲。")
		.Add("REFII_MP_JOINPASTE_ROW", "Join by code (paste)", "Rejoindre par code (coller)", "Per Code beitreten (einfügen)",
			"Unisciti con codice (incolla)", "Unirse con código (pegar)", "Войти по коду (вставить)", "Dołącz kodem (wklej)",
			"Připojit kódem (vložit)", "Csatlakozás kóddal (beillesztés)", "コードで参加（貼り付け）", "코드로 참가 (붙여넣기)",
			"以代碼加入（貼上）")
		.Add("REFII_MP_JOINPASTE_OFFER", "Copy someone's join code, then choose this. A reads your clipboard.",
			"Copiez le code de partie de quelqu'un, puis choisissez ceci. A lit votre presse-papiers.",
			"Kopiere jemandes Beitrittscode und wähle dies. A liest die Zwischenablage.",
			"Copia il codice partita di qualcuno, poi scegli questa voce. A legge gli appunti.",
			"Copia el código de partida de alguien y elige esto. A lee tu portapapeles.",
			"Скопируйте чужой код входа и выберите это. A прочитает буфер обмена.",
			"Skopiuj czyjś kod dołączenia i wybierz to. A odczyta schowek.",
			"Zkopírujte něčí kód hry a zvolte toto. A přečte schránku.",
			"Másold ki valaki csatlakozási kódját, majd válaszd ezt. Az A beolvassa a vágólapot.",
			"相手の参加コードをコピーしてからこれを選んでください。Aでクリップボードを読み取ります。",
			"상대의 참가 코드를 복사한 뒤 이것을 선택하세요. A를 누르면 클립보드를 읽습니다.",
			"複製對方的加入代碼後選擇此項。按 A 讀取剪貼簿。")
		.Add("REFII_MP_JOINPASTE_CONFIRM", "Join code read. A joins that game.", "Code de partie lu. A rejoint cette partie.",
			"Beitrittscode gelesen. A tritt dem Spiel bei.", "Codice letto. A si unisce a quella partita.",
			"Código leído. A se une a esa partida.", "Код прочитан. A — войти в эту игру.", "Kod odczytany. A dołącza do tej gry.",
			"Kód načten. A se připojí k té hře.", "Kód beolvasva. Az A csatlakozik a játékhoz.", "参加コードを読み取りました。Aで参加します。",
			"참가 코드를 읽었습니다. A를 누르면 참가합니다.", "已讀取加入代碼。按 A 加入該遊戲。")
		.Add("REFII_MP_JOINPASTE_EMPTY", "Your clipboard is empty. Copy a join code and choose this again.",
			"Votre presse-papiers est vide. Copiez un code de partie et réessayez.",
			"Die Zwischenablage ist leer. Kopiere einen Beitrittscode und wähle dies erneut.",
			"Gli appunti sono vuoti. Copia un codice partita e riprova.", "El portapapeles está vacío. Copia un código de partida y vuelve a elegir esto.",
			"Буфер обмена пуст. Скопируйте код входа и выберите это снова.", "Schowek jest pusty. Skopiuj kod dołączenia i wybierz to ponownie.",
			"Schránka je prázdná. Zkopírujte kód hry a zvolte toto znovu.", "A vágólap üres. Másolj ki egy csatlakozási kódot, és válaszd újra.",
			"クリップボードが空です。参加コードをコピーしてもう一度選んでください。", "클립보드가 비어 있습니다. 참가 코드를 복사한 뒤 다시 선택하세요.",
			"剪貼簿是空的。請複製加入代碼後再選擇一次。")
		.Add("REFII_MP_JOINPASTE_FRIEND_CODE", "That is a friend code. Use Add a friend for it.",
			"C'est un code ami. Utilisez Ajouter un ami.", "Das ist ein Freundescode. Nutze dafür Freund hinzufügen.",
			"È un codice amico. Usa Aggiungi un amico.", "Es un código de amigo. Usa Añadir un amigo.",
			"Это код друга. Используйте «Добавить друга».", "To kod znajomego. Użyj opcji Dodaj znajomego.",
			"To je kód přítele. Použijte Přidat přítele.", "Ez barátkód. Használd a Barát hozzáadása sort.",
			"それはフレンドコードです。「フレンドを追加」で使ってください。", "친구 코드입니다. 친구 추가에서 사용하세요.",
			"這是好友代碼。請使用「新增好友」。")
		.Add("REFII_MP_JOINPASTE_INVALID", "That is not a join code. Copy the whole code and try again.",
			"Ce n'est pas un code de partie. Copiez tout le code et réessayez.",
			"Das ist kein Beitrittscode. Kopiere den ganzen Code und versuche es erneut.",
			"Non è un codice partita. Copia tutto il codice e riprova.", "No es un código de partida. Copia el código completo e inténtalo de nuevo.",
			"Это не код входа. Скопируйте код целиком и попробуйте снова.", "To nie jest kod dołączenia. Skopiuj cały kod i spróbuj ponownie.",
			"To není kód hry. Zkopírujte celý kód a zkuste to znovu.", "Ez nem csatlakozási kód. Másold ki a teljes kódot, és próbáld újra.",
			"参加コードではありません。コード全体をコピーしてやり直してください。", "참가 코드가 아닙니다. 코드 전체를 복사해 다시 시도하세요.",
			"這不是加入代碼。請複製完整代碼後再試一次。")
		.Add("REFII_MP_JOINPASTE_JOINING", "Joining. The game loads once the host's game answers.",
			"Connexion en cours. La partie se charge dès que celle de l'hôte répond.",
			"Beitritt läuft. Das Spiel lädt, sobald das Spiel des Hosts antwortet.",
			"Accesso in corso. La partita si carica quando risponde quella dell'host.",
			"Uniéndose. La partida se carga cuando responde la del anfitrión.",
			"Подключение. Игра загрузится, когда ответит игра хоста.",
			"Dołączanie. Gra wczyta się, gdy odpowie gra gospodarza.",
			"Připojování. Hra se načte, jakmile odpoví hra hostitele.",
			"Csatlakozás. A játék betölt, amint a házigazda játéka válaszol.",
			"参加しています。ホストのゲームが応答すると読み込みが始まります。",
			"참가 중입니다. 호스트의 게임이 응답하면 불러옵니다.",
			"正在加入。主持人的遊戲回應後便會載入。")
		.Add("REFII_MP_JOINPASTE_REFUSED", "That code could not be used: it may be for the other game, or online play is off.",
			"Ce code n'a pas pu être utilisé : il est peut-être pour l'autre jeu, ou le jeu en ligne est désactivé.",
			"Der Code ging nicht: Er ist vielleicht für das andere Spiel, oder Online-Spiel ist aus.",
			"Impossibile usare il codice: forse è per l'altro gioco, o il gioco online è disattivato.",
			"No se pudo usar el código: quizá es del otro juego o el juego en línea está desactivado.",
			"Код не подошёл: возможно, он для другой игры или сетевая игра выключена.",
			"Nie udało się użyć kodu: może dotyczy drugiej gry albo gra online jest wyłączona.",
			"Kód nešlo použít: možná je pro druhou hru, nebo je hra online vypnutá.",
			"A kód nem használható: lehet, hogy a másik játékhoz tartozik, vagy ki van kapcsolva az online játék.",
			"このコードは使えませんでした。もう一方のゲーム用か、オンラインプレイがオフになっています。",
			"이 코드를 사용할 수 없습니다. 다른 게임용이거나 온라인 플레이가 꺼져 있습니다.",
			"無法使用此代碼：可能屬於另一款遊戲，或線上遊戲已關閉。")
		// REJOIN
		.Add("REFII_MP_REJOIN_ROW", "Rejoin {0}'s game", "Rejoindre la partie de {0}", "Dem Spiel von {0} wieder beitreten",
			"Rientra nella partita di {0}", "Volver a la partida de {0}", "Вернуться в игру {0}", "Wróć do gry gracza {0}",
			"Znovu se připojit ke hře {0}", "Visszatérés {0} játékába", "{0}のゲームに再参加", "{0}의 게임에 다시 참가", "重新加入 {0} 的遊戲")
		.Add("REFII_MP_REJOIN_ABOUT",
			"Your co-op game dropped. A joins it again with the host's join code, if their game is still open. Offered for ten minutes.",
			"Votre partie en coopération s'est coupée. A la rejoint avec le code de l'hôte si sa partie est encore ouverte. Proposé pendant dix minutes.",
			"Dein Koop-Spiel ist abgebrochen. A tritt mit dem Code des Hosts wieder bei, falls sein Spiel noch offen ist. Zehn Minuten lang angeboten.",
			"La partita cooperativa è caduta. A rientra con il codice dell'host, se la sua partita è ancora aperta. Disponibile per dieci minuti.",
			"Tu partida cooperativa se cortó. A vuelve a unirse con el código del anfitrión si su partida sigue abierta. Disponible diez minutos.",
			"Совместная игра прервалась. A снова войдёт по коду хоста, если его игра ещё открыта. Доступно десять минут.",
			"Gra w kooperacji została przerwana. A dołącza ponownie kodem gospodarza, jeśli jego gra jest otwarta. Dostępne przez dziesięć minut.",
			"Kooperativní hra spadla. A se znovu připojí kódem hostitele, pokud je jeho hra otevřená. Nabízeno deset minut.",
			"Megszakadt a kooperatív játék. Az A a házigazda kódjával újra csatlakozik, ha a játéka még nyitva van. Tíz percig elérhető.",
			"協力プレイが切断されました。ホストのゲームが開いていれば、Aでホストの参加コードを使って再参加します。10分間表示されます。",
			"협동 게임 연결이 끊어졌습니다. 호스트의 게임이 열려 있으면 A를 눌러 호스트 코드로 다시 참가합니다. 10분간 표시됩니다.",
			"合作遊戲已中斷。若主持人的遊戲仍開放，按 A 以其加入代碼重新加入。保留十分鐘。")
		.Add("REFII_MP_REJOIN_REFUSED", "That game could not be rejoined: online play may be off.",
			"Impossible de rejoindre cette partie : le jeu en ligne est peut-être désactivé.",
			"Wiederbeitritt nicht möglich: Online-Spiel ist vielleicht aus.",
			"Impossibile rientrare: forse il gioco online è disattivato.", "No se pudo volver a esa partida: quizá el juego en línea está desactivado.",
			"Не удалось вернуться в игру: возможно, сетевая игра выключена.", "Nie można wrócić do gry: gra online może być wyłączona.",
			"Ke hře se nelze znovu připojit: hra online je možná vypnutá.", "Nem sikerült visszatérni: lehet, hogy ki van kapcsolva az online játék.",
			"再参加できませんでした。オンラインプレイがオフかもしれません。", "다시 참가할 수 없습니다. 온라인 플레이가 꺼져 있을 수 있습니다.",
			"無法重新加入：線上遊戲可能已關閉。")
		// CHAT
		.Add("REFII_MP_CHAT_ROW", "Send a message", "Envoyer un message", "Nachricht senden", "Invia un messaggio",
			"Enviar un mensaje", "Отправить сообщение", "Wyślij wiadomość", "Poslat zprávu", "Üzenet küldése", "メッセージを送る",
			"메시지 보내기", "傳送訊息")
		.Add("REFII_MP_CHAT_ABOUT", "A opens the keyboard to send your partner a short message. Theirs appear as notices.",
			"A ouvre le clavier pour envoyer un court message à votre partenaire. Les siens s'affichent en notification.",
			"A öffnet die Tastatur für eine kurze Nachricht an den Partner. Seine erscheinen als Hinweise.",
			"A apre la tastiera per inviare un breve messaggio al partner. I suoi appaiono come avvisi.",
			"A abre el teclado para enviar un mensaje corto a tu compañero. Los suyos aparecen como avisos.",
			"A открывает клавиатуру для короткого сообщения партнёру. Его сообщения приходят уведомлениями.",
			"A otwiera klawiaturę, by wysłać partnerowi krótką wiadomość. Jego wiadomości pojawiają się jako powiadomienia.",
			"A otevře klávesnici pro krátkou zprávu partnerovi. Jeho zprávy se zobrazí jako upozornění.",
			"Az A megnyitja a billentyűzetet egy rövid üzenethez. A társad üzenetei értesítésként jelennek meg.",
			"Aでキーボードを開き、パートナーに短いメッセージを送ります。相手のメッセージは通知で表示されます。",
			"A를 누르면 키보드가 열려 파트너에게 짧은 메시지를 보냅니다. 상대의 메시지는 알림으로 표시됩니다.",
			"按 A 開啟鍵盤傳送簡短訊息給夥伴。對方的訊息會以通知顯示。")
		.Add("REFII_MP_CHAT_ENTRY", "Your message to your co-op partner.", "Votre message pour votre partenaire.",
			"Deine Nachricht an den Koop-Partner.", "Il tuo messaggio per il partner.", "Tu mensaje para tu compañero.",
			"Ваше сообщение партнёру.", "Twoja wiadomość do partnera.", "Vaše zpráva pro spoluhráče.", "Üzeneted a társadnak.",
			"協力プレイのパートナーへのメッセージ。", "협동 파트너에게 보낼 메시지입니다.", "給合作夥伴的訊息。")
		.Add("REFII_MP_CHAT_FROM", "Message from {0}", "Message de {0}", "Nachricht von {0}", "Messaggio da {0}",
			"Mensaje de {0}", "Сообщение от {0}", "Wiadomość od {0}", "Zpráva od {0}", "Üzenet tőle: {0}", "{0}からのメッセージ",
			"{0}의 메시지", "來自 {0} 的訊息")
		.Add("REFII_MP_CHAT_PARTNER", "Your partner", "Votre partenaire", "Dein Partner", "Il tuo partner", "Tu compañero",
			"Ваш партнёр", "Twój partner", "Váš spoluhráč", "A társad", "パートナー", "파트너", "你的夥伴")
		.Add("REFII_MP_CHAT_YOU", "You", "Vous", "Du", "Tu", "Tú", "Вы", "Ty", "Vy", "Te", "あなた", "나", "你")
		.Add("REFII_MP_CHAT_NOT_SENT", "Not sent: turn on Co-op text chat, and play online with a partner.",
			"Non envoyé : activez le chat textuel en coopération et jouez en ligne avec un partenaire.",
			"Nicht gesendet: Schalte den Koop-Textchat ein und spiele online mit einem Partner.",
			"Non inviato: attiva la chat testuale cooperativa e gioca online con un partner.",
			"No enviado: activa el chat de texto cooperativo y juega en línea con un compañero.",
			"Не отправлено: включите текстовый чат и играйте по сети с партнёром.",
			"Nie wysłano: włącz czat tekstowy kooperacji i graj online z partnerem.",
			"Neodesláno: zapněte textový chat kooperace a hrajte online se spoluhráčem.",
			"Nem ment el: kapcsold be a kooperatív szöveges csevegést, és játssz online egy társsal.",
			"送信されませんでした。協力プレイのテキストチャットをオンにし、オンラインでパートナーと遊んでください。",
			"보내지 못했습니다. 협동 텍스트 채팅을 켜고 온라인으로 파트너와 플레이하세요.",
			"未傳送：請開啟合作文字聊天，並與夥伴線上遊玩。")
		// BLOCKING
		.Add("REFII_MP_BLOCK_ROW", "Block this player", "Bloquer ce joueur", "Diesen Spieler blockieren", "Blocca questo giocatore",
			"Bloquear a este jugador", "Заблокировать игрока", "Zablokuj tego gracza", "Zablokovat hráče", "Játékos letiltása",
			"このプレイヤーをブロック", "이 플레이어 차단", "封鎖此玩家")
		.Add("REFII_MP_BLOCK_ABOUT",
			"Hides this player's friend requests, invitations and games, turns down their asks to join and hides their messages. Only on this computer; they are not told.",
			"Masque les demandes d'ami, invitations et parties de ce joueur, refuse ses demandes pour rejoindre et masque ses messages. Sur cet ordinateur seulement ; il n'est pas prévenu.",
			"Blendet Freundschaftsanfragen, Einladungen und Spiele dieses Spielers aus, lehnt Beitrittsanfragen ab und verbirgt Nachrichten. Nur auf diesem PC; er erfährt es nicht.",
			"Nasconde richieste di amicizia, inviti e partite di questo giocatore, rifiuta le sue richieste di unirsi e nasconde i messaggi. Solo su questo PC; non viene avvisato.",
			"Oculta las solicitudes de amistad, invitaciones y partidas de este jugador, rechaza sus peticiones para unirse y oculta sus mensajes. Solo en este equipo; no se le avisa.",
			"Скрывает заявки в друзья, приглашения и игры этого игрока, отклоняет его просьбы войти и скрывает сообщения. Только на этом ПК; игрок не узнает.",
			"Ukrywa zaproszenia do znajomych, zaproszenia i gry tego gracza, odrzuca jego prośby o dołączenie i ukrywa wiadomości. Tylko na tym komputerze; gracz nie jest powiadamiany.",
			"Skryje žádosti o přátelství, pozvánky a hry tohoto hráče, odmítne jeho žádosti o připojení a skryje zprávy. Jen na tomto počítači; hráč se to nedozví.",
			"Elrejti a játékos barátkéréseit, meghívásait és játékait, elutasítja csatlakozási kéréseit, és elrejti üzeneteit. Csak ezen a gépen; nem kap értesítést.",
			"このプレイヤーのフレンド申請・招待・ゲームを隠し、参加希望を断り、メッセージを非表示にします。このPCのみで、相手には通知されません。",
			"이 플레이어의 친구 요청, 초대, 게임을 숨기고 참가 요청을 거절하며 메시지를 숨깁니다. 이 컴퓨터에서만 적용되며 상대는 알 수 없습니다.",
			"隱藏此玩家的好友邀請、遊戲邀請與遊戲，拒絕其加入請求並隱藏其訊息。僅限此電腦，對方不會收到通知。")
		.Add("REFII_MP_BLOCKED_NOW", "{0} is blocked. Unblock them under My game.", "{0} est bloqué. Débloquez-le dans Ma partie.",
			"{0} ist blockiert. Unter Mein Spiel wieder freigeben.", "{0} è bloccato. Sbloccalo in La mia partita.",
			"{0} está bloqueado. Desbloquéalo en Mi partida.", "{0} заблокирован. Разблокировать можно в разделе «Моя игра».",
			"{0} jest zablokowany. Odblokujesz go w Mojej grze.", "{0} je zablokován. Odblokovat lze v Moje hra.",
			"{0} letiltva. A Saját játék alatt oldhatod fel.", "{0}をブロックしました。「自分のゲーム」で解除できます。",
			"{0}을(를) 차단했습니다. 내 게임에서 해제할 수 있습니다.", "已封鎖 {0}。可在「我的遊戲」中解除。")
		.Add("REFII_MP_UNBLOCK_ROW", "Unblock {0}", "Débloquer {0}", "{0} freigeben", "Sblocca {0}", "Desbloquear a {0}",
			"Разблокировать {0}", "Odblokuj {0}", "Odblokovat {0}", "{0} feloldása", "{0}のブロックを解除", "{0} 차단 해제", "解除封鎖 {0}")
		.Add("REFII_MP_UNBLOCK_ABOUT", "A unblocks this player: their requests, invitations and messages show again.",
			"A débloque ce joueur : ses demandes, invitations et messages s'affichent de nouveau.",
			"A gibt den Spieler frei: Anfragen, Einladungen und Nachrichten erscheinen wieder.",
			"A sblocca il giocatore: richieste, inviti e messaggi tornano visibili.",
			"A desbloquea al jugador: sus solicitudes, invitaciones y mensajes vuelven a verse.",
			"A разблокирует игрока: его заявки, приглашения и сообщения снова видны.",
			"A odblokowuje gracza: jego prośby, zaproszenia i wiadomości znów są widoczne.",
			"A hráče odblokuje: jeho žádosti, pozvánky a zprávy se znovu zobrazí.",
			"Az A feloldja a játékost: kérései, meghívásai és üzenetei újra látszanak.",
			"Aでブロックを解除します。申請・招待・メッセージが再び表示されます。",
			"A를 누르면 차단이 해제되어 요청, 초대, 메시지가 다시 표시됩니다.",
			"按 A 解除封鎖：其請求、邀請與訊息會再次顯示。")
		.Add("REFII_MP_UNBLOCKED_NOW", "Unblocked.", "Débloqué.", "Freigegeben.", "Sbloccato.", "Desbloqueado.",
			"Разблокирован.", "Odblokowano.", "Odblokováno.", "Feloldva.", "ブロックを解除しました。", "차단을 해제했습니다.", "已解除封鎖。")
		// THE SETTING
		.Add("REFII_SET_COOP_TEXT_CHAT", "Co-op Text Chat", "Chat textuel en coopération", "Koop-Textchat", "Chat testuale cooperativa",
			"Chat de texto cooperativo", "Текстовый чат", "Czat tekstowy kooperacji", "Textový chat kooperace",
			"Kooperatív szöveges csevegés", "協力プレイのテキストチャット", "협동 텍스트 채팅", "合作文字聊天")
		.Add("REFII_SET_COOP_TEXT_CHAT_DESC",
			"Send short messages to your online co-op partner from the Multiplayer page; theirs appear as notices. Both of you need it on.",
			"Envoyez de courts messages à votre partenaire en ligne depuis la page Multijoueur ; les siens s'affichent en notification. Il faut l'activer des deux côtés.",
			"Sende kurze Nachrichten an deinen Online-Koop-Partner über die Mehrspieler-Seite; seine erscheinen als Hinweise. Beide müssen es einschalten.",
			"Invia brevi messaggi al partner cooperativo online dalla pagina Multigiocatore; i suoi appaiono come avvisi. Va attivato da entrambi.",
			"Envía mensajes cortos a tu compañero en línea desde la página Multijugador; los suyos aparecen como avisos. Ambos deben activarlo.",
			"Короткие сообщения партнёру по сетевой игре со страницы «Сетевая игра»; его сообщения приходят уведомлениями. Включить должны оба.",
			"Wysyłaj krótkie wiadomości partnerowi online ze strony Gra wieloosobowa; jego pojawiają się jako powiadomienia. Obaj muszą to włączyć.",
			"Posílejte krátké zprávy spoluhráči online ze stránky Hra více hráčů; jeho zprávy se zobrazí jako upozornění. Zapnout to musíte oba.",
			"Rövid üzenetek az online kooperatív társnak a Többjátékos oldalról; az övéi értesítésként jelennek meg. Mindkettőtöknek be kell kapcsolnia.",
			"マルチプレイのページからオンラインのパートナーに短いメッセージを送ります。相手のメッセージは通知で表示されます。双方でオンにしてください。",
			"멀티플레이 페이지에서 온라인 협동 파트너에게 짧은 메시지를 보냅니다. 상대의 메시지는 알림으로 표시됩니다. 둘 다 켜야 합니다.",
			"從多人遊戲頁面傳送簡短訊息給線上合作夥伴；對方的訊息會以通知顯示。雙方都需開啟。");
}
