"use strict";

// Loaded by ASF-ui's index.html through the tag the host adds (MenuEntry.cs). ASF-ui has no extension point, so this adds
// one sidebar entry under "Configuration" by copying the look of the entry before it, and shows /plugin-config/ in the
// content area when it is clicked. The page is same-origin; it still refuses to be framed by anyone else
(() => {
	const pageUrl = "/plugin-config/";
	const passwordKey = "asf-plugin-config.ipc-password";
	const label = navigator.language.toLowerCase().startsWith("it") ? "Configurazione plugin" : "Plugin settings";
	let link = null;
	let frame = null;
	let hidden = [];

	function lastConfigurationLink() {
		// The second category of the side navigation holds the configuration links; the last one is the template
		const categories = document.querySelectorAll(".side-navigation .navigation-category");
		return categories.length > 1 ? categories[1].querySelector("a.navigation-link:last-of-type") : null;
	}

	function build(template) {
		const entry = template.cloneNode(true);
		entry.classList.remove("navigation-link--active", "router-link-active", "router-link-exact-active");
		entry.removeAttribute("aria-current");
		entry.setAttribute("href", pageUrl);
		entry.dataset.pluginConfig = "";
		entry.querySelector(".navigation-link__name").textContent = label;

		// The puzzle piece of ASF-ui's own Plugins entry; the entry copied above would repeat the mass editor's icon
		const puzzle = document.querySelector(".side-navigation a[href='/plugins'] svg");
		const icon = entry.querySelector(".navigation-link__icon");
		if (puzzle && icon) icon.replaceChildren(puzzle.cloneNode(true));

		return entry;
	}

	function size() {
		if (!frame) return;
		const footer = document.querySelector(".content .footer");
		const top = frame.getBoundingClientRect().top + window.scrollY;
		frame.style.height = `${Math.max(300, window.innerHeight - top - (footer ? footer.offsetHeight : 0))}px`;
	}

	function open(event) {
		// A click that asks for a new tab or window keeps its meaning: the href is the real page
		if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;

		const content = document.querySelector(".content");
		if (!content) return;

		event.preventDefault();
		if (frame) return;

		// ASF-ui keeps its IPC password in localStorage and the page in sessionStorage: hand it over so nobody types it twice
		try {
			const stored = JSON.parse(localStorage.getItem("asf-ui:ipc-password") ?? "null");
			if (stored && !sessionStorage.getItem(passwordKey)) sessionStorage.setItem(passwordKey, stored);
		} catch {
			// No stored password or blocked storage: the page asks for it
		}

		hidden = [...content.children].filter(child => child.tagName === "MAIN");
		hidden.forEach(child => { child.style.display = "none"; });

		frame = Object.assign(document.createElement("iframe"), { src: pageUrl, title: label });
		frame.style.cssText = "display:block;width:100%;border:0;background:transparent";
		content.insertBefore(frame, content.querySelector(".footer"));

		document.querySelectorAll(".side-navigation .navigation-link--active").forEach(other => {
			other.classList.remove("navigation-link--active", "router-link-exact-active");
			other.dataset.pluginConfigWasActive = "";
		});
		link.classList.add("navigation-link--active");

		size();
	}

	// restore is false when ASF-ui moved on by itself (back button, a redirect): its router already drew the new view and marked
	// the entry for it, so only the frame goes
	function close(restore = true) {
		if (!frame) return;

		frame.remove();
		frame = null;
		hidden.forEach(child => { child.style.display = ""; });
		hidden = [];
		link.classList.remove("navigation-link--active");
		document.querySelectorAll("[data-plugin-config-was-active]").forEach(other => {
			if (restore) other.classList.add("navigation-link--active", "router-link-exact-active");
			delete other.dataset.pluginConfigWasActive;
		});
	}

	function install() {
		// ASF-ui drew a view of its own while the frame is open: the router moved, so the frame must not stay beside it
		if (frame && [...document.querySelectorAll(".content > main")].some(main => !hidden.includes(main))) close(false);

		if (document.querySelector("[data-plugin-config]")) return;

		const template = lastConfigurationLink();
		if (!template) return;

		link = build(template);
		link.addEventListener("click", open);
		template.after(link);
	}

	// Any other entry puts ASF-ui's own view back; clicks are caught on the way down, before the router handles them
	document.addEventListener("click", event => {
		if (!frame || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || event.button !== 0) return;
		if (event.target instanceof Element && event.target.closest(".navigation-link:not([data-plugin-config])")) close();
	}, true);
	window.addEventListener("resize", size);

	// The side navigation is drawn by ASF-ui after this script runs, and again after a sign-in
	// If ASF-ui's markup differs from what this expects, give up quietly: ASF-ui must keep working without the entry
	const observer = new MutationObserver(() => {
		try {
			install();
		} catch {
			observer.disconnect();
		}
	});
	observer.observe(document.documentElement, { childList: true, subtree: true });
	try {
		install();
	} catch {
		observer.disconnect();
	}
})();
