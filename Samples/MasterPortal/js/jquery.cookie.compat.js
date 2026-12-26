// Keeps calls written for the plugin's 2010 version working with jQuery Cookie 1.4.1:
// - $.cookie(name, null) deletes the cookie
// - { raw: true } saves or reads the value without encoding or decoding it
// - a missing cookie reads as null
(function ($) {
	$.cookie = new Proxy($.cookie, {
		apply: function (cookie, self, args) {
			var name = args[0], value = args[1], options = args[2];

			if (value === null) return $.removeCookie(name, options);

			// An object in place of the value holds options for reading, except with $.cookie.json, which can save objects.
			if (typeof value === 'object' && !cookie.json) {
				options = value;
				value = undefined;
			}

			var raw = cookie.raw;

			// 1.4.1 only has a raw setting for all cookies, and it leaves names unencoded too.
			if (options && options.raw && !raw) {
				name = encodeURIComponent(name);
				cookie.raw = true;
			}

			try {
				var result = cookie.call(self, name, value, options);
				return result === undefined ? null : result;
			} finally {
				cookie.raw = raw;
			}
		}
	});
}(jQuery));
