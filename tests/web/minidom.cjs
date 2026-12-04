'use strict';
// Minimal DOM for running Web/ratings.js under node:test without dependencies. It covers only what the script
// and the tests use: elements, text, classList, attributes, a selector subset, events with bubbling, focus and
// a MutationObserver that reports the mutated nodes. createDom() returns an isolated document per test.

function createDom() {
    const observers = [];
    const mutated = [];
    let doc = null;

    function notifyMutation(target) {
        if (!observers.length) { return; }
        if (mutated.length === 0) {
            queueMicrotask(() => {
                const records = mutated.splice(0).map((t) => ({ target: t }));
                observers.slice().forEach((mo) => mo.cb(records, mo));
            });
        }
        mutated.push(target);
    }

    class Node {
        constructor() { this.parentNode = null; this.childNodes = []; this._listeners = {}; }
        get firstChild() { return this.childNodes[0] || null; }
        get nextSibling() { if (!this.parentNode) { return null; } const s = this.parentNode.childNodes; return s[s.indexOf(this) + 1] || null; }
        get nextElementSibling() {
            if (!this.parentNode) { return null; }
            const s = this.parentNode.childNodes;
            for (let i = s.indexOf(this) + 1; i < s.length; i++) { if (s[i].nodeType === 1) { return s[i]; } }
            return null;
        }
        get children() { return this.childNodes.filter((n) => n.nodeType === 1); }
        appendChild(node) { return this.insertBefore(node, null); }
        insertBefore(node, ref) {
            if (node.parentNode) { node.parentNode.removeChild(node); }
            const idx = ref ? this.childNodes.indexOf(ref) : -1;
            if (idx < 0) { this.childNodes.push(node); } else { this.childNodes.splice(idx, 0, node); }
            node.parentNode = this;
            notifyMutation(this);
            return node;
        }
        removeChild(node) {
            const idx = this.childNodes.indexOf(node);
            if (idx < 0) { throw new Error('NotFoundError: removeChild'); }
            // Like a browser: moving or removing the focused element (or an ancestor) drops the focus.
            if (doc._active && node.contains(doc._active)) { doc._active = null; }
            this.childNodes.splice(idx, 1);
            node.parentNode = null;
            notifyMutation(this);
            return node;
        }
        contains(node) { for (let n = node; n; n = n.parentNode) { if (n === this) { return true; } } return false; }
        get textContent() { return this.childNodes.map((c) => c.textContent).join(''); }
        set textContent(v) {
            this.childNodes.forEach((c) => { c.parentNode = null; });
            this.childNodes = [];
            if (v !== '' && v !== null && v !== undefined) { const t = new Text(String(v)); t.parentNode = this; this.childNodes.push(t); }
            notifyMutation(this);
        }
        addEventListener(type, fn) { (this._listeners[type] = this._listeners[type] || []).push(fn); }
        removeEventListener(type, fn) { const l = this._listeners[type] || []; const i = l.indexOf(fn); if (i >= 0) { l.splice(i, 1); } }
        dispatchEvent(ev) {
            ev.target = ev.target || this;
            let stopped = false;
            ev.stopPropagation = () => { stopped = true; };
            ev.preventDefault = () => { ev.defaultPrevented = true; };
            for (let n = this; n && !stopped; n = n.parentNode) {
                ev.currentTarget = n;
                (n._listeners[ev.type] || []).slice().forEach((fn) => fn.call(n, ev));
            }
            return !ev.defaultPrevented;
        }
    }

    class Text extends Node {
        constructor(data) { super(); this.nodeType = 3; this.data = data; }
        get textContent() { return this.data; }
        set textContent(v) { this.data = String(v); }
        cloneNode() { return new Text(this.data); }
    }

    class ClassList {
        constructor(el) { this.el = el; }
        _get() { return (this.el.getAttribute('class') || '').split(/\s+/).filter(Boolean); }
        _set(list) { this.el._attrs.set('class', list.join(' ')); }
        add(...c) { const l = this._get(); c.forEach((x) => { if (l.indexOf(x) < 0) { l.push(x); } }); this._set(l); }
        remove(...c) { this._set(this._get().filter((x) => c.indexOf(x) < 0)); }
        contains(c) { return this._get().indexOf(c) >= 0; }
        toggle(c, force) { const want = force === undefined ? !this.contains(c) : !!force; if (want) { this.add(c); } else { this.remove(c); } return want; }
    }

    const PROP_ATTRS = { href: 'href', title: 'title', type: 'type', src: 'src', rel: 'rel', htmlFor: 'for', download: 'download', placeholder: 'placeholder' };

    class Element extends Node {
        constructor(tag) {
            super();
            this.nodeType = 1;
            this.tagName = tag.toUpperCase();
            this.localName = tag.toLowerCase();
            this._attrs = new Map();
            this.classList = new ClassList(this);
            this.style = {};
            this.value = '';
            this.disabled = false;
        }
        getAttribute(n) { return this._attrs.has(n) ? this._attrs.get(n) : null; }
        setAttribute(n, v) { this._attrs.set(n, String(v)); }
        hasAttribute(n) { return this._attrs.has(n); }
        removeAttribute(n) { this._attrs.delete(n); }
        get className() { return this.getAttribute('class') || ''; }
        set className(v) { this._attrs.set('class', String(v)); }
        get id() { return this.getAttribute('id') || ''; }
        set id(v) { this._attrs.set('id', String(v)); }
        get hidden() { return this._attrs.has('hidden'); }
        set hidden(v) { if (v) { this._attrs.set('hidden', ''); } else { this._attrs.delete('hidden'); } }
        get tabIndex() { const t = this.getAttribute('tabindex'); return t === null ? (this.localName === 'button' || this.localName === 'a' ? 0 : -1) : Number(t); }
        set tabIndex(v) { this._attrs.set('tabindex', String(v)); }
        get innerHTML() { return this.childNodes.map(serialize).join(''); }
        set innerHTML(html) {
            this.childNodes.forEach((c) => { c.parentNode = null; });
            this.childNodes = [];
            parseHTML(String(html)).forEach((n) => { n.parentNode = this; this.childNodes.push(n); });
            notifyMutation(this);
        }
        get offsetWidth() { return 0; }
        get offsetHeight() { return 0; }
        getBoundingClientRect() { return { left: 0, top: 0, right: 0, bottom: 0, width: 0, height: 0 }; }
        focus() { doc._active = this; }
        blur() { if (doc._active === this) { doc._active = null; } }
        matches(sel) { return matchesSelectorList(this, parseSelectorList(sel)); }
        closest(sel) { const list = parseSelectorList(sel); for (let n = this; n && n.nodeType === 1; n = n.parentNode) { if (matchesSelectorList(n, list)) { return n; } } return null; }
        querySelectorAll(sel) { const list = parseSelectorList(sel); const out = []; walk(this, (n) => { if (matchesSelectorList(n, list)) { out.push(n); } }); return out; }
        querySelector(sel) { return this.querySelectorAll(sel)[0] || null; }
        cloneNode(deep) {
            const c = new Element(this.localName);
            this._attrs.forEach((v, k) => c._attrs.set(k, v));
            if (deep) { this.childNodes.forEach((ch) => { const cc = ch.cloneNode(true); cc.parentNode = c; c.childNodes.push(cc); }); }
            return c;
        }
    }
    Object.keys(PROP_ATTRS).forEach((p) => {
        Object.defineProperty(Element.prototype, p, {
            get() { return this.getAttribute(PROP_ATTRS[p]) || ''; },
            set(v) { this._attrs.set(PROP_ATTRS[p], String(v)); },
        });
    });

    function walk(root, fn) { root.childNodes.forEach((c) => { if (c.nodeType === 1) { fn(c); walk(c, fn); } }); }

    function serialize(n) {
        if (n.nodeType === 3) { return n.data.replace(/&/g, '&amp;').replace(/</g, '&lt;'); }
        let s = '<' + n.localName;
        n._attrs.forEach((v, k) => { s += ' ' + k + '="' + v.replace(/"/g, '&quot;') + '"'; });
        return s + '>' + n.childNodes.map(serialize).join('') + '</' + n.localName + '>';
    }

    // Enough HTML for the script's static markup (icons) and for test fixtures.
    function parseHTML(html) {
        const root = new Element('#root');
        const stack = [root];
        // Names and unquoted values exclude quotes, '=', '<', '>' and '`' (as in HTML): one way to match, no ReDoS.
        const re = /<\/([a-zA-Z0-9-]+)\s*>|<([a-zA-Z0-9-]+)((?:\s+[^\s"'=<>/]+(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?)*)\s*(\/?)>|([^<]+)/g;
        const unescape = (s) => s.replace(/&quot;/g, '"').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&');
        let m;
        while ((m = re.exec(html))) {
            const top = stack[stack.length - 1];
            if (m[1]) { if (stack.length > 1) { stack.pop(); } continue; }
            if (m[5] !== undefined) { const t = new Text(unescape(m[5])); t.parentNode = top; top.childNodes.push(t); continue; }
            const el = new Element(m[2]);
            const attrRe = /([^\s"'=<>/]+)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s"'=<>`]+)))?/g;
            let a;
            while ((a = attrRe.exec(m[3] || ''))) { el._attrs.set(a[1], unescape(a[2] !== undefined ? a[2] : (a[3] !== undefined ? a[3] : (a[4] || '')))); }
            el.parentNode = top;
            top.childNodes.push(el);
            if (!m[4] && ['img', 'br', 'input', 'link', 'meta', 'path'].indexOf(m[2].toLowerCase()) < 0) { stack.push(el); }
        }
        const nodes = root.childNodes.slice();
        nodes.forEach((n) => { n.parentNode = null; });
        return nodes;
    }

    /* ---------- selectors: compound (tag, #id, .class, [attr op value], :not()), descendant and child ---------- */
    const selectorCache = new Map();
    function splitTop(s, sepRe) {
        const out = [];
        let depth = 0;
        let quote = null;
        let cur = '';
        for (let i = 0; i < s.length; i++) {
            const ch = s[i];
            if (quote) { cur += ch; if (ch === quote) { quote = null; } continue; }
            if (ch === '"' || ch === "'") { quote = ch; cur += ch; continue; }
            if (ch === '(' || ch === '[') { depth++; } else if (ch === ')' || ch === ']') { depth--; }
            if (depth === 0 && sepRe.test(ch)) { out.push(cur); cur = ''; continue; }
            cur += ch;
        }
        out.push(cur);
        return out;
    }
    function parseSelectorList(sel) {
        if (selectorCache.has(sel)) { return selectorCache.get(sel); }
        const list = splitTop(sel, /,/).map((s) => s.trim()).filter(Boolean).map((complex) => {
            const tokens = splitTop(complex.replace(/\s*>\s*/g, ' > '), /\s/).filter(Boolean);
            const parts = [];
            let comb = ' ';
            tokens.forEach((t) => { if (t === '>') { comb = '>'; } else { parts.push({ comb, compound: parseCompound(t) }); comb = ' '; } });
            return parts;
        });
        selectorCache.set(sel, list);
        return list;
    }
    function parseCompound(t) {
        const c = { tag: null, id: null, classes: [], attrs: [], nots: [] };
        let i = 0;
        const ident = () => { const m = /^[a-zA-Z0-9_-]+/.exec(t.slice(i)); if (!m) { throw new Error('SyntaxError: bad selector token ' + t); } i += m[0].length; return m[0]; };
        if (t[0] === '*') { i = 1; } else if (/[a-zA-Z]/.test(t[0])) { c.tag = ident().toLowerCase(); }
        while (i < t.length) {
            const ch = t[i];
            if (ch === '.') { i++; c.classes.push(ident()); } else if (ch === '#') { i++; c.id = ident(); } else if (ch === '[') {
                const end = findClose(t, i, '[', ']');
                const body = t.slice(i + 1, end);
                const m = /^\s*([a-zA-Z0-9_-]+)\s*(?:([*^$~|]?=)\s*(?:"([^"]*)"|'([^']*)'|([^\s\]]+)))?\s*$/.exec(body);
                if (!m) { throw new Error('SyntaxError: bad attribute selector [' + body + ']'); }
                c.attrs.push({ name: m[1], op: m[2] || null, value: m[3] !== undefined ? m[3] : (m[4] !== undefined ? m[4] : m[5]) });
                i = end + 1;
            } else if (t.startsWith(':not(', i)) {
                const end = findClose(t, i + 4, '(', ')');
                c.nots.push(parseSelectorList(t.slice(i + 5, end)));
                i = end + 1;
            } else { throw new Error('SyntaxError: unsupported selector part in ' + t); }
        }
        return c;
    }
    function findClose(t, start, open, close) {
        let depth = 0;
        let quote = null;
        for (let i = start; i < t.length; i++) {
            const ch = t[i];
            if (quote) { if (ch === quote) { quote = null; } continue; }
            if (ch === '"' || ch === "'") { quote = ch; continue; }
            if (ch === open) { depth++; } else if (ch === close) { depth--; if (depth === 0) { return i; } }
        }
        throw new Error('SyntaxError: unbalanced ' + t);
    }
    function matchCompound(el, c) {
        if (!el || el.nodeType !== 1) { return false; }
        if (c.tag && el.localName !== c.tag) { return false; }
        if (c.id && el.getAttribute('id') !== c.id) { return false; }
        for (const k of c.classes) { if (!el.classList.contains(k)) { return false; } }
        for (const a of c.attrs) {
            const v = el.getAttribute(a.name);
            if (v === null) { return false; }
            if (a.op === '=' && v !== a.value) { return false; }
            if (a.op === '*=' && v.indexOf(a.value) < 0) { return false; }
            if (a.op === '^=' && !v.startsWith(a.value)) { return false; }
            if (a.op === '$=' && !v.endsWith(a.value)) { return false; }
        }
        for (const n of c.nots) { if (matchesSelectorList(el, n)) { return false; } }
        return true;
    }
    function matchParts(el, parts, idx) {
        if (!matchCompound(el, parts[idx].compound)) { return false; }
        if (idx === 0) { return true; }
        if (parts[idx].comb === '>') { return matchParts(el.parentNode, parts, idx - 1); }
        for (let a = el.parentNode; a && a.nodeType === 1; a = a.parentNode) { if (matchParts(a, parts, idx - 1)) { return true; } }
        return false;
    }
    function matchesSelectorList(el, list) { return list.some((parts) => matchParts(el, parts, parts.length - 1)); }

    class Document extends Node {
        constructor() {
            super();
            this.nodeType = 9;
            this.documentElement = new Element('html');
            this.head = new Element('head');
            this.body = new Element('body');
            this.documentElement.appendChild(this.head);
            this.documentElement.appendChild(this.body);
            this.documentElement.parentNode = this;
            this.childNodes = [this.documentElement];
            this.title = '';
            this.currentScript = null;
            this._active = null;
        }
        get activeElement() { return this._active || this.body; }
        createElement(t) { return new Element(t); }
        createTextNode(s) { return new Text(String(s)); }
        getElementById(id) { return this.documentElement.querySelector('#' + id); }
        querySelectorAll(sel) { return this.documentElement.querySelectorAll(sel); }
        querySelector(sel) { return this.querySelectorAll(sel)[0] || null; }
    }

    class MutationObserver {
        constructor(cb) { this.cb = cb; }
        observe() { observers.push(this); }
        disconnect() { const i = observers.indexOf(this); if (i >= 0) { observers.splice(i, 1); } }
    }

    doc = new Document();
    const fragment = (html) => parseHTML(html)[0];
    return { document: doc, MutationObserver, fragment };
}

module.exports = { createDom };
