namespace Refii.Text;

/// <summary>
/// THE SAVE TOOLS' WORDS (9B-5a AAA-35): the quicksave's and quickload's notices, the quickload key's
/// name on the Controls page, and the Saves page's backups row, in every culture
/// <see cref="Cultures"/> states. Shared by every title; added to <see cref="Shared"/> as it is built.
/// The notices are the bundled quicksave mod's own translations, carried over.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The save tools' words, added to <paramref name="table"/>.</summary>
	private static Table WithSaveWords(Table table) => table
		.Add("REFII_CONTROLS_KEY_QUICK_LOAD", "Quick load", "Chargement rapide", "Schnellladen", "Caricamento rapido",
			"Carga rápida", "Быстрая загрузка", "Szybkie wczytanie", "Rychlé načtení", "Gyorsbetöltés", "クイックロード",
			"빠른 불러오기", "快速載入")
		.Add("REFII_QUICKSAVE_TITLE", "Quicksave", "Sauvegarde rapide", "Schnellspeichern", "Salvataggio rapido",
			"Guardado rápido", "Быстрое сохранение", "Szybki zapis", "Rychlé uložení", "Gyorsmentés", "クイックセーブ",
			"빠른 저장", "快速儲存")
		.Add("REFII_QUICKSAVE_SAVE_ALONE_ONLY", "Quicksave works in a single-player game only.",
			"La sauvegarde rapide ne fonctionne qu'en partie solo.", "Schnellspeichern funktioniert nur im Einzelspielermodus.",
			"Il salvataggio rapido funziona solo nelle partite a giocatore singolo.",
			"El guardado rápido solo funciona en partidas de un jugador.", "Быстрое сохранение работает только в одиночной игре.",
			"Szybki zapis działa tylko w grze jednoosobowej.", "Rychlé uložení funguje jen ve hře pro jednoho hráče.",
			"A gyorsmentés csak egyjátékos játékban működik.", "クイックセーブはシングルプレイ時のみ使用できます。",
			"빠른 저장은 싱글 플레이 게임에서만 작동합니다.", "快速儲存僅能在單人遊戲中使用。")
		.Add("REFII_QUICKSAVE_LOAD_ALONE_ONLY", "Quickload works in a single-player game only.",
			"Le chargement rapide ne fonctionne qu'en partie solo.", "Schnellladen funktioniert nur im Einzelspielermodus.",
			"Il caricamento rapido funziona solo nelle partite a giocatore singolo.",
			"La carga rápida solo funciona en partidas de un jugador.", "Быстрая загрузка работает только в одиночной игре.",
			"Szybkie wczytanie działa tylko w grze jednoosobowej.", "Rychlé načtení funguje jen ve hře pro jednoho hráče.",
			"A gyorsbetöltés csak egyjátékos játékban működik.", "クイックロードはシングルプレイ時のみ使用できます。",
			"빠른 불러오기는 싱글 플레이 게임에서만 작동합니다.", "快速載入僅能在單人遊戲中使用。")
		.Add("REFII_QUICKSAVE_NONE_YET", "There is no quicksave yet. Quicksave to make one.",
			"Aucune sauvegarde rapide pour l'instant. Faites une sauvegarde rapide pour en créer une.",
			"Es gibt noch keinen Schnellspeicherstand. Speichere schnell, um einen anzulegen.",
			"Non c'è ancora un salvataggio rapido. Esegui un salvataggio rapido per crearne uno.",
			"Aún no hay ningún guardado rápido. Haz un guardado rápido para crear uno.",
			"Быстрого сохранения пока нет. Сделайте быстрое сохранение, чтобы создать его.",
			"Nie ma jeszcze szybkiego zapisu. Wykonaj szybki zapis, aby go utworzyć.",
			"Zatím neexistuje žádné rychlé uložení. Vytvoř ho rychlým uložením.",
			"Még nincs gyorsmentés. Készíts egyet gyorsmentéssel.",
			"クイックセーブがまだありません。クイックセーブして作成してください。",
			"아직 빠른 저장이 없습니다. 빠른 저장으로 만드십시오.", "目前還沒有快速存檔。請先快速儲存以建立一個。")
		.Add("REFII_QUICKSAVE_CANT_LOAD_NOW", "You can't quickload right now.",
			"Impossible de charger rapidement pour le moment.", "Schnellladen ist gerade nicht möglich.",
			"Non puoi eseguire un caricamento rapido adesso.", "Ahora no puedes hacer una carga rápida.",
			"Сейчас нельзя выполнить быструю загрузку.", "Nie możesz teraz wykonać szybkiego wczytania.",
			"Teď nelze provést rychlé načtení.", "Most nem lehet gyorsbetölteni.", "現在はクイックロードできません。",
			"지금은 빠른 불러오기를 할 수 없습니다.", "現在無法快速載入。")
		.Add("REFII_QUICKSAVE_LOAD_FAILED", "The quicksave could not be loaded.",
			"La sauvegarde rapide n'a pas pu être chargée.", "Der Schnellspeicherstand konnte nicht geladen werden.",
			"Impossibile caricare il salvataggio rapido.", "No se ha podido cargar el guardado rápido.",
			"Не удалось загрузить быстрое сохранение.", "Nie udało się wczytać szybkiego zapisu.",
			"Rychlé uložení se nepodařilo načíst.", "A gyorsmentést nem sikerült betölteni.",
			"クイックセーブをロードできませんでした。", "빠른 저장을 불러올 수 없습니다.", "無法載入快速存檔。")
		.Add("REFII_QUICKSAVE_CANT_SAVE_NOW", "You can't save right now.", "Impossible de sauvegarder pour le moment.",
			"Speichern ist gerade nicht möglich.", "Non puoi salvare adesso.", "Ahora no puedes guardar.",
			"Сейчас нельзя сохраниться.", "Nie możesz teraz zapisać gry.", "Teď nelze ukládat.", "Most nem lehet menteni.",
			"現在はセーブできません。", "지금은 저장할 수 없습니다.", "現在無法儲存。")
		.Add("REFII_QUICKSAVE_GAME_NOT_SAVED", "The game did not save. Nothing was quicksaved.",
			"La partie n'a pas été sauvegardée. Aucune sauvegarde rapide n'a été faite.",
			"Das Spiel wurde nicht gespeichert. Es wurde nichts schnellgespeichert.",
			"La partita non è stata salvata. Nessun salvataggio rapido eseguito.",
			"La partida no se ha guardado. No se ha hecho ningún guardado rápido.",
			"Игра не сохранена. Быстрое сохранение не создано.", "Gra nie została zapisana. Nie wykonano szybkiego zapisu.",
			"Hra se neuložila. Nic nebylo rychle uloženo.", "A játék nem mentett. Gyorsmentés nem készült.",
			"ゲームはセーブされませんでした。クイックセーブは作成されていません。",
			"게임이 저장되지 않았습니다. 빠른 저장도 되지 않았습니다.", "遊戲未儲存。沒有建立快速存檔。")
		.Add("REFII_QUICKSAVE_SAVED", "Quicksaved.", "Sauvegarde rapide effectuée.", "Schnell gespeichert.",
			"Salvataggio rapido eseguito.", "Guardado rápido completado.", "Быстрое сохранение выполнено.",
			"Wykonano szybki zapis.", "Rychle uloženo.", "Gyorsmentés kész.", "クイックセーブしました。", "빠른 저장했습니다.",
			"已快速儲存。")
		.Add("REFII_QUICKSAVE_NOT_KEPT", "The game saved, but the quicksave could not be kept.",
			"La partie a été sauvegardée, mais la sauvegarde rapide n'a pas pu être conservée.",
			"Das Spiel wurde gespeichert, aber der Schnellspeicherstand konnte nicht behalten werden.",
			"La partita è stata salvata, ma non è stato possibile conservare il salvataggio rapido.",
			"La partida se ha guardado, pero no se ha podido conservar el guardado rápido.",
			"Игра сохранена, но быстрое сохранение оставить не удалось.",
			"Gra została zapisana, ale nie udało się zachować szybkiego zapisu.",
			"Hra se uložila, ale rychlé uložení se nepodařilo ponechat.",
			"A játék elmentve, de a gyorsmentést nem sikerült megtartani.",
			"ゲームはセーブされましたが、クイックセーブを残せませんでした。",
			"게임은 저장되었지만 빠른 저장을 보관할 수 없습니다.", "遊戲已儲存，但無法保留快速存檔。")
		.Add("REFII_QUICKSAVE_LOADED", "Quickloaded the save from {0}.", "Sauvegarde rapide de {0} chargée.",
			"Schnellspeicherstand von {0} Uhr geladen.", "Caricato il salvataggio rapido delle {0}.",
			"Cargado el guardado rápido de las {0}.", "Загружено быстрое сохранение от {0}.",
			"Wczytano szybki zapis z godziny {0}.", "Načteno rychlé uložení z {0}.", "Betöltve a {0}-kor készült gyorsmentés.",
			"{0}のクイックセーブをロードしました。", "{0}에 만든 빠른 저장을 불러왔습니다.", "已載入 {0} 的快速存檔。")
		// The Saves page (Engine_UiSaveOptions).
		.Add("REFII_SAVES", "Saves", "Sauvegardes", "Spielstände", "Salvataggi", "Partidas guardadas", "Сохранения",
			"Zapisy", "Uložené hry", "Mentések", "セーブデータ", "저장", "存檔")
		.Add("REFII_SET_SAVE_BACKUPS", "Save Backups", "Copies de sauvegarde", "Spielstand-Sicherungen",
			"Copie dei salvataggi", "Copias de seguridad", "Резервные копии сохранений", "Kopie zapasowe zapisów",
			"Zálohy uložených her", "Mentések biztonsági másolatai", "セーブのバックアップ", "저장 백업", "存檔備份")
		.Add("REFII_SET_SAVE_BACKUPS_DESC",
			"How many backups of each save to keep. A copy is taken each time the game saves; 0 takes none.",
			"Nombre de copies conservées pour chaque sauvegarde. Une copie est faite à chaque sauvegarde ; 0 n'en fait aucune.",
			"Wie viele Sicherungen pro Spielstand behalten werden. Bei jedem Speichern entsteht eine Kopie; 0 legt keine an.",
			"Quante copie tenere di ogni salvataggio. Se ne crea una a ogni salvataggio; con 0 nessuna.",
			"Cuántas copias guardar de cada partida. Se hace una cada vez que el juego guarda; 0 no hace ninguna.",
			"Сколько резервных копий каждого сохранения хранить. Копия делается при каждом сохранении; 0 — без копий.",
			"Ile kopii każdego zapisu przechowywać. Kopia powstaje przy każdym zapisie; 0 wyłącza kopie.",
			"Kolik záloh každé uložené hry ponechat. Záloha vznikne při každém uložení; 0 žádnou nevytváří.",
			"Mentésenként hány biztonsági másolat maradjon. Minden mentéskor készül egy; 0 esetén egy sem.",
			"各セーブに残すバックアップの数。ゲームがセーブするたびにコピーを作ります。0 で作りません。",
			"각 저장마다 보관할 백업 수입니다. 게임이 저장할 때마다 복사본을 만듭니다. 0이면 만들지 않습니다.",
			"每個存檔保留的備份數量。遊戲每次存檔時都會複製一份；設為 0 則不備份。");
}
