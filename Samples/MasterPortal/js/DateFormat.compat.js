// Adds what the portal needs to the dateformats library in DateFormat.js, under the name the portal uses for it.
// This keeps its own reference, because another date library on the page can replace dateFormat.
var dateFormatConverter = dateFormat;

(function (converter) {
	var convert = converter.convert;
	var makeLiteral = converter.momentJs.MakeLiteral;

	// A missing format converts to an empty string.
	converter.convert = function (format, sourceRules, destRules) {
		return convert(format || '', sourceRules, destRules);
	};

	// Moment uses square brackets around literal text, so replace every one inside it, not only the first.
	converter.momentJs.MakeLiteral = function (literal) {
		return makeLiteral(literal.replace(/\[/g, '(').replace(/\]/g, ')'));
	};
}(dateFormatConverter));

// Use the link text as the tooltip of heading links with a blank title.
$(document).ready(function () {
	$('h3>a').each(function () {
		var title = $(this).attr('title');
		if (title != null && !title.trim()) {
			$(this).attr('title', $(this).text());
		}
	});
});
