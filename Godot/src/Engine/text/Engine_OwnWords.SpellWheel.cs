namespace Refii.Text;

public static partial class Engine_OwnWords
{
	/// <summary>
	/// Fable 2's spell wheel (its prompts, its notice and the abilities book's chooser) and the pause list's Extras
	/// row.
	/// </summary>
	private static Table WithSpellWheelWords(Table table) => table
		.Add("REFII_SPELL_WHEEL_READY", "Release to ready", "Relâcher pour préparer", "Loslassen zum Bereitmachen", "Rilascia per preparare", "Suelta para preparar", "Отпустите, чтобы приготовить", "Puść, aby przygotować", "Uvolněním připravíte", "Engedd el a felkészítéshez", "離して準備", "떼어서 준비", "放開以備妥")
		.Add("REFII_SPELL_WHEEL_CHANGE", "Change spell", "Changer de sort", "Zauber wechseln", "Cambia incantesimo", "Cambiar hechizo", "Сменить заклинание", "Zmień czar", "Změnit kouzlo", "Varázslat cseréje", "呪文を変更", "주문 변경", "更換法術")
		.Add("REFII_SPELL_WHEEL_CANCEL", "Cancel", "Annuler", "Abbrechen", "Annulla", "Cancelar", "Отмена", "Anuluj", "Zrušit", "Mégse", "キャンセル", "취소", "取消")
		.Add("REFII_SPELL_WHEEL_NO_SPELLS", "No spells learned", "Aucun sort appris", "Keine Zauber erlernt", "Nessun incantesimo appreso", "No has aprendido hechizos", "Нет изученных заклинаний", "Brak poznanych czarów", "Žádná naučená kouzla", "Nincs megtanult varázslat", "呪文を習得していません", "배운 주문 없음", "尚未學會任何法術")
		.Add("REFII_SPELL_WHEEL_PLACE", "Place", "Placer", "Platzieren", "Posiziona", "Colocar", "Поместить", "Umieść", "Umístit", "Elhelyezés", "配置", "배치", "放置")
		.Add("REFII_SPELL_WHEEL_EMPTY", "Empty", "Vider", "Leeren", "Svuota", "Vaciar", "Очистить", "Opróżnij", "Vyprázdnit", "Ürítés", "空にする", "비우기", "清空")
		.Add("REFII_SPELL_WHEEL_CLOSE", "Close", "Fermer", "Schließen", "Chiudi", "Cerrar", "Закрыть", "Zamknij", "Zavřít", "Bezárás", "閉じる", "닫기", "關閉")
		.Add("REFII_F2_SPELL_WHEEL_BUTTON", "Spell Wheel", "Roue des sorts", "Zauberrad", "Ruota incantesimi", "Rueda de hechizos", "Колесо заклинаний", "Koło czarów", "Kolo kouzel", "Varázskerék", "呪文ホイール", "주문 휠", "法術轉盤")
		.Add("REFII_F2_EXTRAS", "Extras", "Extras", "Extras", "Extra", "Extras", "Дополнительно", "Dodatki", "Doplňky", "Extrák", "エクストラ", "추가 기능", "額外功能");
}
