// The parts of Modernizr that jquery.elastislide.js uses. Load this file first.
// Every current browser supports CSS transitions and transforms, with no prefix on the property names.
window.Modernizr = {
	csstransitions: true,
	csstransforms: true,
	prefixed: function (name) {
		return name;
	}
};
