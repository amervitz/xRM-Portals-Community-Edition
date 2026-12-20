var portal = portal || {};

portal.initializeHtmlEditors = (function ($) {
	var fonts = [
		"Angsana New", "Arial", "Arial Black", "Calibri Light", "Calibri", "Cambria",
		"Candara", "Century Gothic", "Comic Sans MS", "Consolas", "Constantia", "Corbel",
		"Cordia New", "Courier New", "DaunPenh", "Franklin Gothic Book",
		"Franklin Gothic Demi", "Franklin Gothic Medium", "Garamond", "Gautami",
		"Georgia", "Impact", "Iskoola Pota", "Kalinga", "Kartika", "Latha",
		"Leelawadee UI", "Lucida Console", "Lucida Handwriting", "Lucida Sans Unicode",
		"Mangal", "Nirmala UI", "Nyala", "Palatino Linotype", "Raavi", "Segoe UI",
		"Shruti", "Sitka Heading", "Sitka Text", "Sylfaen", "TW Cen MT", "Tahoma",
		"Times New Roman", "Times", "Trebuchet MS", "Tunga", "Verdana", "Vrinda",
		"\u30e1\u30a4\u30ea\u30aa", "\u4eff\u5b8b", "\u5fae\u8edf\u6b63\u9ed1\u9ad4",
		"\u5fae\u8f6f\u96c5\u9ed1", "\u65b0\u5b8b\u4f53", "\u65b0\u7d30\u660e\u9ad4",
		"\u696d\u4f53", "\u6a19\u6977\u9ad4", "\u6e38\u30b4\u30b7\u30c3\u30af",
		"\u6e38\u660e\u671d", "\u96b6\u4e66", "\u9ed1\u4f53", "\uad74\ub9bc",
		"\uad81\uc11c", "\ub3cb\uc6c0", "\ub9d1\uc740 \uace0\ub515", "\ubc14\ud0d5",
		"\ubc14\ud0d5\uccb4", "\uff2d\uff33 \uff30\u30b4\u30b7\u30c3\u30af",
		"\uff2d\uff33 \uff30\u660e\u671d"
	];
	var sizes = ["8pt", "9pt", "10pt", "11pt", "12pt", "14pt", "16pt", "18pt",
		"20pt", "22pt", "24pt", "26pt", "28pt", "36pt", "48pt", "72pt"];
	var languages = [
		"ar", "az", "bg", "bn", "by", "ca", "cs", "da", "de", "el", "es", "es_ar",
		"et", "fa", "fi", "fr", "he", "hr", "hu", "id", "it", "ja", "ko", "lt", "mn",
		"my", "nb", "nl", "ph", "pl", "pt", "pt_br", "ro", "rs", "rs_latin", "ru",
		"sk", "sl", "sq", "sv", "th", "tr", "ua", "vi", "zh_cn", "zh_tw"
	];
	var editorLanguages = [
		"ar", "bg", "ca", "cs", "da", "de", "el", "en", "es", "et", "eu", "fi", "fr",
		"gl", "he", "hi", "hr", "hu", "id", "it", "ja", "kk", "ko", "lt", "lv", "ms",
		"nb", "nl", "pl", "pt", "pt_br", "ro", "rs", "rs_latin", "ru", "sk", "sl", "sv",
		"th", "tr", "ua", "vi", "zh", "zh_cn", "zh_hk", "zh_tw"
	];
	var languageAliases = {
		"no": "nb",
		"pt-br": "pt_br",
		"sr": "rs",
		"sr-cyrl-cs": "rs",
		"sr-latn": "rs_latin",
		"sr-latn-cs": "rs_latin",
		"sr-latn-rs": "rs_latin",
		"uk": "ua",
		"zh-cn": "zh_cn",
		"zh-hk": "zh_hk",
		"zh-sg": "zh_cn",
		"zh-tw": "zh_tw"
	};
	var languageRequests = {};
	portal.htmlEditorLanguageCodes = editorLanguages.slice();
	var customLanguages = {
		en: {
			alignment: "Alignment",
			attach: "File attachment",
			blockquote: "Block quote",
			editPost: "Edit post",
			fontFamily: "Font Family",
			fontSize: "Font Size",
			formattedText: "Formatted text",
			help: "Accessibility instructions",
			helpMessage: "Alt+F10 moves to the toolbar. Use Tab to navigate and Enter to apply a command. Escape returns to the editor. Ctrl+B, Ctrl+I, Ctrl+U and Ctrl+K format text or add a link. Ctrl+Z undoes changes.",
			indent: "Indent",
			ltr: "Text direction from left to right",
			outdent: "Outdent",
			painter: "Format painter",
			painterHint: "Select the text to apply this formatting. Press Escape to cancel.",
			placeholder: "Enter text...",
			placeholderModal: "Edit your post...",
			rtl: "Text direction from right to left"
		},
		fr: {
			alignment: "Alignement",
			attach: "Pièce jointe",
			blockquote: "Citation",
			editPost: "Modifier la publication",
			fontFamily: "Police",
			fontSize: "Taille de police",
			formattedText: "Texte mis en forme",
			help: "Instructions d'accessibilité",
			helpMessage: "Alt+F10 déplace le focus vers la barre d'outils. Utilisez Tab pour naviguer et Entrée pour appliquer une commande. Échap revient à l'éditeur. Ctrl+B, Ctrl+I, Ctrl+U et Ctrl+K mettent le texte en forme ou ajoutent un lien. Ctrl+Z annule les modifications.",
			indent: "Augmenter le retrait",
			ltr: "Sens du texte de gauche à droite",
			outdent: "Diminuer le retrait",
			painter: "Reproduire la mise en forme",
			painterHint: "Sélectionnez le texte auquel appliquer cette mise en forme. Appuyez sur Échap pour annuler.",
			placeholder: "Saisissez du texte...",
			placeholderModal: "Modifiez votre publication...",
			rtl: "Sens du texte de droite à gauche"
		}
	};

	function getEditorLanguage() {
		var language = ($("html").attr("data-lang") || "en").toLowerCase();
		var shortLanguage = language.split("-")[0];
		var trumbowygLanguage = languageAliases[language] || languageAliases[shortLanguage];

		trumbowygLanguage = trumbowygLanguage || (languages.indexOf(language.replace("-", "_")) >= 0
			? language.replace("-", "_")
			: shortLanguage);

		return editorLanguages.indexOf(trumbowygLanguage) >= 0
			? trumbowygLanguage
			: "en";
	}

	function getCustomLanguage(language) {
		return $.extend(
			true,
			{},
			customLanguages.en,
			$.trumbowyg.langs[language],
			customLanguages[language]
		);
	}

	function setToolbarIcon($button, icon, label) {
		var textIcons = {
			help: "?",
			ltr: "\u2192",
			rtl: "\u2190"
		};
		var $icon = textIcons[icon]
			? $("<span>").addClass("html-editor-text-icon").text(textIcons[icon])
			: $("<span>").addClass("fa fa-" + icon);

		$button
			.off("mousedown")
			.empty()
			.append($icon.attr("aria-hidden", "true"))
			.attr({ title: label, "aria-label": label });
	}

	function initializeEditor(textarea, language) {
		var $textarea = $(textarea);

		if ($textarea.data("trumbowyg") || textarea.disabled || textarea.readOnly) {
			return;
		}

		var $form = $textarea.closest("form");
		var $file = $form.find("input[type='file']").first();
		var isModal = $textarea.closest(".modal").length > 0;
		var customLanguage = getCustomLanguage(language);
		var groups = [
			["undo", "redo", "painter"],
			["strong", "em", "underline", "del"],
			["foreColor", "backColor", "removeformat"],
			["unorderedList", "orderedList", "outdent", "indent"],
			["alignment", "ltr", "rtl", "blockquote"],
			["subscript", "superscript"],
			["link", "table", "help"]
		];
		var customButtons = {
			alignment: {
				dropdown: ["justifyLeft", "justifyCenter", "justifyRight", "justifyFull"],
				ico: "justifyLeft",
				title: customLanguage.alignment
			},
			blockquote: {
				fn: "formatBlock",
				param: "blockquote",
				title: customLanguage.blockquote
			},
			indent: { title: customLanguage.indent },
			outdent: { title: customLanguage.outdent },
			painter: { fn: function () {}, hasIcon: false },
			ltr: { fn: function () {}, hasIcon: false },
			rtl: { fn: function () {}, hasIcon: false },
			attach: { fn: function () {}, hasIcon: false },
			help: { fn: function () {}, hasIcon: false }
		};

		if ($file.length && !isModal) {
			groups[groups.length - 1].unshift("attach");
		}

		$textarea.trumbowyg({
			autogrow: false,
			placeholder: isModal ? customLanguage.placeholderModal : customLanguage.placeholder,
			btns: groups,
			btnsDef: customButtons,
			semantic: true,
			lang: language,
			svgPath: ($("[data-app-path]").data("app-path") || "/") + "js/trumbowyg/ui/icons.svg"
		});

		var $box = $textarea.closest(".trumbowyg-box");
		var $editor = $box.find(".trumbowyg-editor").first();
		var $toolbar = $box.find(".trumbowyg-button-pane").first();
		var savedRange = null;
		var paint = null;
		var $help = $("<div>").addClass("html-editor-help").attr("role", "status").hide().insertAfter($toolbar);

		$textarea.data("html-editor", true);
		$editor.attr({
			role: "textbox",
			"aria-label": isModal ? customLanguage.editPost : customLanguage.formattedText,
			"aria-multiline": "true"
		});
		$toolbar.attr({ role: "toolbar", "aria-label": "Formatting" });

		if (!$form.data("html-editor-submit-bound")) {
			$form
				.data("html-editor-submit-bound", true)
				.on("submit.htmlEditor", function () {
					$(this).find(".html-editors textarea").each(function () {
						var $editorBox = $(this).closest(".trumbowyg-box");
						var $currentEditor = $editorBox.find(".trumbowyg-editor").first();

						if ($currentEditor.length) {
							this.value = $currentEditor.html();
						}
					});
				});
		}

		function sync() {
			textarea.value = $editor.html();
		}

		function saveRange() {
			var selection = window.getSelection();

			if (selection.rangeCount && $editor[0].contains(selection.getRangeAt(0).commonAncestorContainer)) {
				savedRange = selection.getRangeAt(0).cloneRange();
			}
		}

		function restoreRange() {
			$editor[0].focus();

			if (savedRange && $editor[0].contains(savedRange.commonAncestorContainer)) {
				var selection = window.getSelection();
				selection.removeAllRanges();
				selection.addRange(savedRange);
			}
		}

		function command(name, value) {
			document.execCommand(name, false, value);
		}

		function applyFontSize(value) {
			command("styleWithCSS", false);

			var selection = window.getSelection();
			if (selection.isCollapsed) {
				var marker = document.createElement("span");
				marker.style.fontSize = value;
				marker.textContent = "\u200b";
				saveRange();

				if (savedRange) {
					savedRange.insertNode(marker);
					selection.collapse(marker.firstChild, 1);
				}

				return;
			}

			command("fontSize", "7");
			$editor.find("font[size='7']").each(function () {
				$(this).removeAttr("size").css("font-size", value);
			});
		}

		function cancelPainter() {
			paint = null;
			$toolbar.find(".trumbowyg-painter-button")
				.removeClass("trumbowyg-active")
				.attr("aria-pressed", "false");
			$editor.css("cursor", "");
			$help.hide();
		}

		function tell(message) {
			$help.text(message).show();
		}

		function tool(name, label, icon, action) {
			var $button = $toolbar.find(".trumbowyg-" + name + "-button");
			setToolbarIcon($button, icon, label);

			$button
				.on("mousedown", function (event) {
					saveRange();
					event.preventDefault();
				})
				.on("click", function (event) {
					event.preventDefault();
					action($button);
					sync();
				});
		}

		tool("help", customLanguage.help, "help", function () {
			if ($help.is(":visible")) {
				$help.hide();
			} else {
				tell(customLanguage.helpMessage);
			}
		});

		tool("attach", customLanguage.attach, "paperclip", function () {
			$file.trigger("click");
		});

		["ltr", "rtl"].forEach(function (direction) {
			tool(
				direction,
				customLanguage[direction],
				direction,
				function () {
					restoreRange();
					var range = savedRange;

					if (!range) {
						return;
					}

					var blocks = $editor.find("p, li, h1, h2, h3, h4, h5, h6, td, blockquote, div")
						.filter(function () { return range.intersectsNode(this); })
						.toArray();

					blocks.forEach(function (block) {
						block.dir = direction;
						block.style.textAlign = "start";
					});
				}
			);
		});

		tool("painter", customLanguage.painter, "pencil", function ($button) {
			if (paint) {
				cancelPainter();
				return;
			}

			restoreRange();
			saveRange();

			if (!savedRange) {
				return;
			}

			var node = savedRange.startContainer.nodeType === 3
				? savedRange.startContainer.parentNode
				: savedRange.startContainer.childNodes[savedRange.startOffset] || $editor[0];
			var style = window.getComputedStyle(node.nodeType === 1 ? node : node.parentNode);

			paint = {
				face: style.fontFamily.split(",")[0].replace(/["']/g, ""),
				size: style.fontSize,
				color: style.color,
				background: style.backgroundColor,
				bold: parseInt(style.fontWeight, 10) >= 600,
				italic: style.fontStyle === "italic",
				underline: style.textDecorationLine.indexOf("underline") >= 0,
				strike: style.textDecorationLine.indexOf("line-through") >= 0
			};

			$button.addClass("trumbowyg-active").attr("aria-pressed", "true");
			$editor.css("cursor", "crosshair");
			tell(customLanguage.painterHint);
		});

		var selects = [];
		[
			{ key: "fontFamily", label: customLanguage.fontFamily, values: fonts, initial: "Segoe UI", width: 137 },
			{ key: "fontSize", label: customLanguage.fontSize, values: sizes, initial: "11pt", width: 69 }
		].forEach(function (definition) {
			var $select = $("<select>")
				.attr({ "aria-label": definition.label, title: definition.label })
				.css("width", definition.width);

			definition.values.forEach(function (value) {
				$select.append(new Option(value.replace(/pt$/, ""), value));
			});
			$select.val(definition.initial);
			$select
				.on("mousedown focus", saveRange)
				.on("change", function () {
					restoreRange();
					if (definition.key === "fontSize") {
						applyFontSize(this.value);
					} else {
						command("fontName", this.value);
					}
					sync();
					saveRange();
				});
			selects.push($select);
		});
		$toolbar.find(".trumbowyg-strong-button").parent().before(selects);

		$editor
			.on("input blur", sync)
			.on("mouseup keyup", function () {
				saveRange();

				if (!savedRange) {
					return;
				}

				var node = savedRange.startContainer.nodeType === 3
					? savedRange.startContainer.parentNode
					: savedRange.startContainer;
				var style = window.getComputedStyle(node);
				var font = style.fontFamily.split(",")[0].replace(/["']/g, "");
				var size = Math.round(parseFloat(style.fontSize) * 0.75) + "pt";

				if (fonts.indexOf(font) >= 0) {
					selects[0].val(font);
				}
				if (sizes.indexOf(size) >= 0) {
					selects[1].val(size);
				}
				if (!paint || savedRange.collapsed) {
					return;
				}

				var selectedPaint = paint;
				cancelPainter();
				command("removeFormat");
				command("fontName", selectedPaint.face);
				command("foreColor", selectedPaint.color);
				if (selectedPaint.background !== "rgba(0, 0, 0, 0)") {
					command("hiliteColor", selectedPaint.background);
				}
				[
					["bold", selectedPaint.bold],
					["italic", selectedPaint.italic],
					["underline", selectedPaint.underline],
					["strikeThrough", selectedPaint.strike]
				].forEach(function (entry) {
					if (entry[1] !== document.queryCommandState(entry[0])) {
						command(entry[0]);
					}
				});
				applyFontSize(selectedPaint.size);
				sync();
			});

		$toolbar.find("button").each(function () {
			var $button = $(this);
			this.tabIndex = 0;

			if (!$button.attr("aria-label") && $button.attr("title")) {
				$button.attr("aria-label", $button.attr("title"));
			}
		});

		$box.on("keydown", function (event) {
			if (event.altKey && event.key === "F10") {
				event.preventDefault();
				saveRange();
				$toolbar.find("button").first().focus();
			} else if (event.key === "Escape") {
				cancelPainter();
				restoreRange();
			}
		});

	}

	return function () {
		var language = getEditorLanguage();

		function initializeEditors() {
			$.trumbowyg.langs[language] = $.extend(
				true,
				{},
				$.trumbowyg.langs.en,
				$.trumbowyg.langs[language],
				getCustomLanguage(language)
			);
			$(".html-editors textarea").each(function () {
				initializeEditor(this, language);
			});
		}

		if (language === "en" || languageRequests[language]) {
			if (languageRequests[language]) {
			languageRequests[language].done(initializeEditors);
			} else {
			initializeEditors();
			}
			return;
		}

		var pluginLanguage = $.extend(true, {}, $.trumbowyg.langs[language]);
		var load = $.Deferred().resolve().promise();
		if (languages.indexOf(language) >= 0) {
			load = load.then(function () {
			return $.getScript(
				($("[data-app-path]").data("app-path") || "/") +
				"js/trumbowyg/langs/" + language + ".min.js"
			);
			}).then(function () {
			$.trumbowyg.langs[language] = $.extend(
				true,
				$.trumbowyg.langs[language],
				pluginLanguage
			);
			});
		}
		load = load.then(function () {
			return $.getScript(
			($("[data-app-path]").data("app-path") || "/") +
			"js/html-editor-languages/" + language + ".js"
			);
		});
		languageRequests[language] = load;

		languageRequests[language]
			.done(initializeEditors)
			.fail(function () {
			console.warn("Trumbowyg language '" + language + "' could not be loaded; using English.");
			language = "en";
			initializeEditors();
			});
	};
})(window.jQuery);
