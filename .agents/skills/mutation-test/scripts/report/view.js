'use strict';
const $=id=>document.getElementById(id);
const data=JSON.parse($('data').textContent);
const paths={
 home:'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
 diff:'M3 7h17l-4-4 M21 17H4l4 4 M17 11l4-4 M7 13l-4 4',
 risk:'M4 20v-6h3v6z M11 20V9h3v11z M18 20V4h3v16z',
 code:'m7 6-6 6 6 6m10-12 6 6-6 6M14 4l-4 16',
 test:'M9 3h6 M10 3v6l-6 10q-.6 2 2 2h12q2.6 0 2-2L14 9V3 M8 14h8',
 ai:'M10 3q0 9-8 9 8 0 8 9 0-9 8-9-8 0-8-9M19 2v6 M16 5h6 M19 16v5 M16.5 18.5h5',
 time:'M3 11a9 9 0 1 1 2.4 7.1M3 4v7h6M12 7v5l3 2',
 arrow:'M4 12h16 M14 6l6 6-6 6',chev:'M9 6l6 6-6 6',close:'M5 5l14 14M5 19 19 5',
 sun:'M16 12a4 4 0 1 1-8 0 4 4 0 0 1 8 0M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1',
 moon:'M20 14A9 9 0 0 1 10 3 9 9 0 1 0 20 14Z',trend:'M2 17l7-7 4 4 8-9M14 5h7v7',
 fall:'M2 7l7 7 4-4 8 9M14 19h7v-7',play:'M6 4v16l13-8Z',back:'M20 12H4 M10 6l-6 6 6 6',
 clear:'M5 12l5 5L20 6'
};
const icon=k=>`<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${paths[k]}"/></svg>`;
const esc=s=>String(s??'').replace(/[<>"'&]/g,k=>({'<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;','&':'&amp;'}[k]));
Object.assign(paths,{branch:'M6 3v12 M18 9q0 8-9 9 M9 18a3 3 0 1 1-6 0 3 3 0 1 1 6 0 M21 6a3 3 0 1 1-6 0 3 3 0 1 1 6 0',source:'M5 3h10l4 4v14H5z M14 3v5h5 M9 12h6 M9 16h6', pending:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0 M12 7v5l3 2', search:'M17 17l5 5 M18 10a8 8 0 1 1-16 0 8 8 0 0 1 16 0', equal:'M5 9h14 M5 15h14'});

const modules = data.modules;
const pane = $('view');
const drawer = $('drawer');
const sections = {
    home: ['home', 'Обзор', 'Сравнение мутаций'],
    matrix: ['test', 'Все мутации', 'Результаты по мутациям'],
    code: ['code', 'Изменения кода', 'Изменения в коде'],
    sources: ['source', 'Источники', 'Источники и условия проверки']
};
const labels = {
    Regression: ['Регрессия', 'negative'], LostCoverage: ['Потеря покрытия', 'negative'],
    NewSurvivor: ['Новая выжившая', 'warning'], Weak: ['Покрыта, но выжила', 'warning'],
    Improved: ['Теперь поймана', 'positive'], Covered: ['Покрыта и поймана', 'positive'],
    Inherited: ['Выжила повторно', 'warning'], Uncovered: ['Без покрытия', 'uncertain'],
    Inconclusive: ['Нет вывода', 'uncertain'], Ambiguous: ['Несколько совпадений', 'uncertain'],
    Unresolved: ['Без привязки', 'uncertain'], OutsideScope: ['Вне выборки', 'muted'],
    New: ['Только в ветке', 'info'], Missing: ['Только в базе', 'muted'],
    Pending: ['Без сравнения', 'uncertain'], Stable: ['Поймана повторно', 'positive']
};
const statuses = {
    Killed: ['Поймана', 'positive', 'clear'], Survived: ['Выжила', 'warning', 'close'],
    NoCoverage: ['Нет покрытия', 'uncertain', 'pending'], Invalid: ['Невалидна', 'muted', 'close'],
    Skipped: ['Пропущена', 'muted', 'pending'], Inconclusive: ['Нет вывода', 'uncertain', 'pending']
};
const moduleStates = {
    Complete: 'Сопоставлено', Partial: 'Частично', Exploratory: 'Архив', Unavailable: 'Нет сравнения',
    Single: 'Один отчёт'
};
const filters = {
    risk: ['Regression', 'LostCoverage', 'NewSurvivor', 'Weak'],
    better: ['Improved', 'Covered'],
    gaps: ['Ambiguous', 'Unresolved', 'Inconclusive', 'Pending', 'OutsideScope'],
    repeated: ['Inherited']
};
const kinds = Object.keys(labels);
const rows = modules.flatMap((m, mod) => m.rows.map(row => ({ ...row, mod })))
    .sort((a, b) => kinds.indexOf(a.kind) - kinds.indexOf(b.kind));
rows.forEach((row, id) => { row.id = id; });
const main = row => row.note ? row[row.note.side][0] : row.head[0] ?? row.base[0];
const focus = rows.filter(r => r.note || filters.risk.includes(r.kind) || filters.better.includes(r.kind));
if (!focus.length) focus.push(...rows.filter(r => main(r).status === 'Survived'));
if (!focus.length && rows.length) focus.push(rows[0]);
const base = esc(data.target);
const head = esc(data.source);
const file = path => path.split('/').at(-1);
const title = item => file(item.path) + (item.line ? ':' + item.line : '');
const operator = item => item.operator.split('.').at(-1).replace(/Mutator$/, '');
const dot = tone => `<i class="dot ${tone}"></i>`;
const badge = (value, tone = 'info') => `<span class="badge ${tone}">${esc(value)}</span>`;
const tone = mod => ['info', 'uncertain', 'positive', 'warning'][mod % 4];
const link = (action, label) => `<button class="link" ${action}>${esc(label)} ${icon('arrow')}</button>`;
const source = m => (m.head ?? m.base).run;
const sides = row => [...row.base, ...row.head];
const matches = (row, key) => key === 'all' || row.kind === key || filters[key]?.includes(row.kind);
const paired = r => r.base.length === 1 && r.head.length === 1 && !filters.gaps.includes(r.kind);
const pct = n => n.toLocaleString('ru-RU', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
let tab = 'home', active = 0, filter = 'all', moduleId = -1, query = '', page = 0;
const pageSize = 50;

function menu() {
    $('menu').innerHTML = Object.entries(sections).map(([id, [glyph, name]]) =>
        `<button data-tab="${id}" ${tab === id ? 'class="active" aria-current="page"' : ''}>
        ${icon(glyph)} ${name}${id === 'matrix' ? `<span class="end">${rows.length}</span>` : ''}</button>`).join('');
    $('modules').innerHTML = modules.map((m, i) =>
        `<button data-module="${i}" class="${tab === 'matrix' && moduleId === i ? 'active' : ''}">
        ${dot(tone(i))}${esc(m.name)}<span class="end">${m.rows.length}</span></button>`).join('');
    $('theme').innerHTML = document.documentElement.classList.contains('light')
        ? icon('moon') + ' Тёмная тема' : icon('sun') + ' Светлая тема';
}

function color(value) {
    const tokens = /("(?:[^"\\]|\\.)*"|'[^']*'|\b(?:fun|val|var|true|false|for|in|all|require|assertFalse|assertEquals|return|class|if|while|init|override|private|public|static|void|bool|int|Boolean|Int|String|[0-9]+)\b)/g;
    return value.split(tokens).map((w, i) => i % 2
        ? `<span class="${/^['"]/.test(w) ? 'literal' : 'kw'}">${esc(w)}</span>` : esc(w)).join('');
}

function codeLine(number, kind, value, previous) {
    const sign = kind === 'plus' ? '+' : kind === 'minus' ? '−' : '';
    let html = color(value);
    if (previous != null) {
        let start = 0, end = 0;
        const limit = Math.min(value.length, previous.length);
        while (start < limit && value[start] === previous[start]) start++;
        while (end < limit - start && value.at(-end - 1) === previous.at(-end - 1)) end++;
        let cut = value.length - end;
        // Adjacent string literals can share a quote at the insertion boundary.
        if (start < cut && /["']/.test(value[start - 1]) && value[start - 1] === value[cut - 1]) {
            start--;
            cut--;
        }
        if (start < cut) {
            html = color(value.slice(0, start)) + '<mark>' + esc(value.slice(start, cut)) + '</mark>' +
                color(value.slice(cut));
        }
    }
    return `<div class="ln ${kind}"><span>${esc(number)}</span><b>${sign}</b><code>${html}</code></div>`;
}

function codeBox(name, content, tag = '') {
    return `<div class="codebox"><div class="codecap"><span>${icon('code')}${esc(name)}</span>
        ${tag ? `<code>${esc(tag)}</code>` : ''}</div>${content}</div>`;
}

function patch(change) {
    let a = 0, b = 0;
    const lines = change.patch.trimEnd().split(/\r?\n/).map((line, i, all) => {
        const hunk = line.match(/^@@ -(\d+)(?:,\d+)? \+(\d+)/);
        if (hunk) {
            a = Number(hunk[1]);
            b = Number(hunk[2]);
            return codeLine('', 'context', line);
        }
        if (!a && !b) return codeLine('', 'context', line);
        if (line.startsWith('-')) return codeLine(a++, 'minus', line.slice(1));
        if (line.startsWith('+')) {
            const singleEdit = all[i - 1]?.startsWith('-') && !all[i - 2]?.startsWith('-')
                && !all[i + 1]?.startsWith('+');
            return codeLine(b++, 'plus', line.slice(1), singleEdit ? all[i - 1].slice(1) : null);
        }
        if (line.startsWith(' ')) {
            a++;
            return codeLine(b++, '', line.slice(1));
        }
        return codeLine('', 'context', line);
    });
    return codeBox(file(change.path), lines.join(''));
}

function snippet(item, name = 'Исходный код') {
    if (!item.excerpt.length) {
        return `<p>Точная строка не установлена. PIT указал ${esc(item.reportedLine ?? '—')}.
            Проверьте метод и индексы инструкций.</p>`;
    }
    const source = item.excerpt.map(l => codeLine(l.n, l.focus ? 'focusline' : '', l.code)).join('');
    return codeBox(title(item), source, name);
}

function result(items, big = false) {
    if (items.length !== 1) return badge(items.length ? `${items.length} вариантов` : 'Нет данных', 'muted');
    const [label, style, glyph] = statuses[items[0].status];
    return big ? `<b class="${style}">${icon(glyph)}${label}</b>` : badge(label, style);
}

function pairStatus(row) {
    return `<div class="beforeafter"><div><small>${base}</small>${result(row.base, true)}</div>
        ${icon('arrow')}<div><small>${head}</small>${result(row.head, true)}</div></div>`;
}

function summary() {
    const n = rows.filter(paired).length;
    const count = key => rows.filter(r => matches(r, key)).length;
    const probes = rows.filter(r => r.note?.probe).length;
    const cards = [
        ['risk', 'Новые риски', 'negative', 'fall', `Регрессий ${count('Regression')} · Потерь покрытия ${count('LostCoverage')}`],
        ['better', 'Теперь пойманы', 'positive', 'trend', `Из ${n} сопоставленных пар`],
        ['repeated', 'Выжили повторно', 'warning', 'equal', 'В обеих версиях'],
        ['gaps', 'Без сравнения', 'uncertain', 'pending', `Точечных проверок ${probes}`]
    ];
    return `<section class="stats">${cards.map(([key, label, style, glyph, hint]) => {
        const value = count(key);
        const unknown = !n && !value && key !== 'gaps';
        return `<button class="stat ${value ? style : ''}" data-kind="${key}">
            <span>${label}${icon(glyph)}</span><strong>${unknown ? '—' : value}</strong>
            <small>${unknown ? 'Нет сопоставимых пар' : hint}</small></button>`;
    }).join('')}</section>`;
}

function observation(row) {
    if (!row.note) return '';
    const { side, probe } = row.note;
    const branch = side === 'base' ? base : head;
    const sha = modules[row.mod][side].run.revision;
    const revision = branch + (typeof sha === 'string' && sha ? ' · ' + esc(sha.slice(0, 8)) : '');
    const label = probe ? 'Отдельная проверка' : 'Наблюдение';
    const outcome = probe ? ' · ' + badge(...statuses[probe.result]) : '';
    return `<p class="probe">${label} · ${revision}${outcome}</p>`;
}

function spotlight() {
    const row = focus[active];
    if (!row) return `<section class="panel section"><h2>Нет данных для сравнения</h2>
        <p>Проверьте статусы и выборки запусков.</p>${link('data-tab="sources"', 'Открыть источники')}</section>`;
    const item = main(row);
    const m = modules[row.mod];
    const note = row.note;
    const nav = focus.length > 1 ? `<div class="switch">
        <button data-step="-1" aria-label="Предыдущий пример">${icon('back')}</button>
        <small>${active + 1} / ${focus.length}</small>
        <button data-step="1" aria-label="Следующий пример">${icon('arrow')}</button></div>` : '';
    return `<section class="panel feature"><div class="panelhead"><h2>Разбор результатов</h2>${nav}</div>
        <div class="featurebody"><div class="overline">${dot(tone(row.mod))}${esc(m.name)} · ${source(m).engine}
        ${badge(...labels[row.kind])}</div>
        <h3>${esc(note?.title ?? title(item))}</h3>${pairStatus(row)}
        <p>${esc(note?.summary ?? item.description ?? item.operator)}</p>
        ${observation(row)}
        ${snippet(item)}
        ${note?.change != null ? `<details><summary>Изменения в MR</summary>${patch(data.changes[note.change])}</details>` : ''}
        ${link(`data-open="${row.id}"`, 'Посмотреть мутацию и тесты')}</div></section>`;
}

function bar(name, counts) {
    const total = counts.Killed + counts.Survived + counts.NoCoverage;
    // Use fixed-size runs of cells for small selections and a compact proportional bar for large ones.
    const cells = n => total <= 40 ? n : Math.round(n * 40 / total);
    const ok = cells(counts.Killed);
    const end = cells(counts.Killed + counts.Survived);
    const segments = [['positive', ok], ['warning', end - ok], ['uncertain', cells(total) - end]];
    const description = `${counts.Killed} поймано, ${counts.Survived} выжило, ${counts.NoCoverage} без покрытия`;
    return `<div class="bars" title="${description}"><span>${name}</span>
        <div class="segments" role="img" aria-label="${description}">
        ${segments.map(([style, n]) => `<i class="${style}"></i>`.repeat(n)).join('')}</div>
        <b>${counts.Killed}/${total}</b></div>`;
}

function unmatched(m) {
    if (m.status !== 'Single') return '<p>Нет сопоставимых пар. Проверьте источники.</p>';
    const side = m.base ?? m.head;
    if (!side.counts || !side.run.count) return `<p>Нет данных для сравнения · ${esc(side.run.status)}</p>`;
    return `<p>Доступен только один прогон.</p>
        <div class="legend"><span>${dot('positive')}Пойманы ${side.counts.Killed}</span>
        <span>${dot('warning')}Выжили ${side.counts.Survived}</span>
        ${side.counts.NoCoverage ? `<span>${dot('uncertain')}Нет покрытия ${side.counts.NoCoverage}</span>` : ''}</div>`;
}

function scope(m, mod) {
    const comparable = m.rows.filter(paired);
    const totals = side => {
        const counts = { Killed: 0, Survived: 0, NoCoverage: 0 };
        for (const r of comparable) counts[r[side][0].status]++;
        return counts;
    };
    const a = totals('base'), b = totals('head'), n = comparable.length;
    const delta = 100 * (b.Killed - a.Killed) / n;
    const direction = delta > 0 ? 'positive' : delta < 0 ? 'negative' : 'muted';
    const probeCount = m.rows.filter(r => r.note?.probe).length;
    const differences = m.files.base.length + m.files.head.length;
    const scopeLinks = [m.files.added.length && 'Новые файлы · ' + m.files.added.length,
        differences && 'Различия выборок · ' + differences].filter(Boolean);
    return `<div class="group"><div class="groupname"><b>${dot(tone(mod))}${esc(m.name)}</b>
        ${badge(moduleStates[m.status], m.status === 'Complete' ? 'info' : 'uncertain')}</div>
        ${n ? `<small>Доля пойманных в ${n} парах</small>
            <div class="rate">${pct(a.Killed * 100 / n)}% ${icon('arrow')}
            <strong class="ink ${direction}">${pct(b.Killed * 100 / n)}%</strong>
            <em class="ink ${direction}">${delta > 0 ? '+' : ''}${pct(delta)} п. п.</em></div>
            ${bar('База', a)}${bar('Ветка', b)}
            <div class="legend"><span>${dot('positive')}Пойманы</span><span>${dot('warning')}Выжили</span>
            ${a.NoCoverage || b.NoCoverage ? `<span>${dot('uncertain')}Нет покрытия</span>` : ''}</div>` :
            unmatched(m)}
        ${probeCount ? `<p>Независимых проверок ${probeCount}</p>` : ''}
        ${m.unmapped.length ? `<p>Вне выборки ${m.unmapped.length}</p>` : ''}
        ${scopeLinks.length ? `<div>${link('data-tab="sources"', scopeLinks.join(' · '))}</div>` : ''}
        ${m.rows.length ? link(`data-module="${mod}"`, `Все результаты · ${m.rows.length}`) :
            link('data-tab="sources"', 'Причины пропуска')}</div>`;
}

function overview() {
    const n = rows.filter(paired).length;
    pane.innerHTML = `${summary()}<div class="grid">${spotlight()}
        <section class="panel scope"><div class="panelhead"><h2>Охват сравнения</h2></div>
        ${modules.map(scope).join('')}</section></div>
        <button class="ribbon panel" data-tab="code">${icon('diff')}<span><b>Что вошло в сравнение</b>
        <small>Модулей ${modules.length} · Сопоставимых пар ${n} · Фрагментов изменений ${data.changes.length}</small>
        </span>${icon('chev')}</button>
        <p class="asideNote">${data.explore ? 'Архивные данные. Актуальность для текущего MR не подтверждена.' :
            'Доли рассчитаны только по парам с определёнными результатами.'}
        Точечные проверки учитываются отдельно. ${link('data-tab="sources"', 'Проверить источники')}</p>`;
}

function matrix() {
    const choices = { all: 'Все результаты', risk: 'Новые риски', better: 'Теперь пойманы',
        gaps: 'Без вывода', ...Object.fromEntries(kinds.map(k => [k, labels[k][0]])) };
    if (filter === 'repeated') filter = 'Inherited';
    pane.innerHTML = `<section class="panel"><div class="filters"><label class="search">${icon('search')}
        <input id="query" type="search" aria-label="Поиск" placeholder="Файл, метод, тест или оператор"></label>
        <select id="group" aria-label="Модуль"><option value="-1">Все модули</option>
        ${modules.map((m, i) => `<option value="${i}">${esc(m.name)}</option>`).join('')}</select>
        <select id="kind" aria-label="Результат">${Object.entries(choices).map(([k, name]) =>
            `<option value="${k}">${name}</option>`).join('')}</select></div>
        <div id="count" class="count" aria-live="polite"></div><div id="results"></div></section>`;
    $('query').value = query;
    $('kind').value = filter;
    $('group').value = moduleId;
    list();
}

function list() {
    const needle = query.trim().toLowerCase();
    const filtered = rows.filter(r => (moduleId < 0 || r.mod === moduleId) && matches(r, filter) &&
        (!needle || sides(r).some(x => [x.path, x.operator, x.description, x.bytecode?.method,
            x.bytecode?.class, x.killedBy?.join(' '), x.coveredBy?.join(' '), r.note?.title, modules[r.mod].name]
            .join(' ').toLowerCase().includes(needle))));
    const start = page * pageSize;
    const visible = filtered.slice(start, start + pageSize);
    $('count').innerHTML = `<span>Найдено ${filtered.length} из ${rows.length}</span>
        ${filter !== 'all' || query || moduleId >= 0 ? link('data-tab="matrix"', 'Сбросить') : ''}`;
    $('results').innerHTML = !visible.length
        ? '<div class="emptymsg">По этим условиям результатов нет</div>'
        : `<div class="pair thead"><span>Файл и метод</span><span>Изменение</span><span>${base}</span><span>${head}</span></div>
        ${visible.map(r => {
            const item = main(r), code = item.bytecode;
            const method = code ? `${code.method} · #${code.indexes.join(', ')}` : modules[r.mod].name;
            return `<button class="pair" data-open="${r.id}"><span>${esc(title(item))}<small>${esc(method)}</small></span>
                <span>${badge(...labels[r.kind])}<small>${esc(operator(item))}</small></span>
                <span data-name="${base}">${result(r.base)}</span><span data-name="${head}">${result(r.head)}</span>
                ${icon('chev')}</button>`;
        }).join('')}
        ${filtered.length <= pageSize ? '' : `<div class="pager section">
            <button data-page="-1" ${page ? '' : 'disabled'}>Назад</button>
            <span>${start + 1}–${start + visible.length} из ${filtered.length}</span>
            <button data-page="1" ${start + pageSize >= filtered.length ? 'disabled' : ''}>Далее</button></div>`}`;
}

function fields(values) {
    return `<dl>${Object.entries(values).filter(([, value]) => value != null)
        .map(([key, value]) => `<dt>${key}</dt><dd>${esc(value)}</dd>`).join('')}</dl>`;
}

function mutatoEdit({ original, replacement, line }) {
    if (original == null) return '';
    if (typeof replacement !== 'string') return '<p>Текст замены недоступен.</p>';
    const title = replacement === '' ? 'Удаление Mutato' : 'Замена Mutato';
    return codeBox(title, codeLine(line, 'minus', original) + codeLine(line, 'plus', replacement));
}

function proof(x, name) {
    const byte = x.bytecode;
    const tests = (title, names) => names?.length ?
        `<details><summary>${title} · ${names.length}</summary><pre>${esc(names.join('\n'))}</pre></details>` : '';
    return `<h3>${name} · ${badge(...statuses[x.status])}</h3>
        <code class="mono wrap">${esc(x.path)}</code>${snippet(x, name)}
        ${mutatoEdit(x)}
        <p>${esc(x.description)}</p>
        ${fields({ 'Оператор': x.operator, 'Статус движка': x.rawStatus, 'Класс': byte?.class,
            'Метод': byte?.method, 'Сигнатура': byte?.descriptor, 'Инструкции': byte?.indexes.join(', '),
            'Блоки': byte?.blocks.join(', '), 'Строка PIT': x.reportedLine, 'Запущено тестов': x.testsRun,
            'Причина': x.reason })}
        ${tests('Поймали мутацию', x.killedBy)}${tests('Покрывающие тесты', x.coveredBy)}`;
}

function details(id) {
    const r = rows[id], note = r.note;
    drawer.innerHTML = `<div class="drawerhead"><div>${badge(...labels[r.kind])}
        <h2>${esc(title(main(r)))}</h2></div>
        <button data-close aria-label="Закрыть">${icon('close')}</button></div>
        <div class="detail">${pairStatus(r)}
        ${note ? `<h3>${esc(note.title)}</h3><p>${esc(note.summary)}</p>` : ''}
        ${observation(r)}
        ${note?.probe ? `<p>${esc(note.probe.evidence)}</p>` : ''}
        ${note?.change != null ? patch(data.changes[note.change]) : ''}
        ${r.match ? `<small>Сопоставление · ${esc(r.match)}</small>` : ''}
        ${r.head.map(x => proof(x, head)).join('')}${r.base.map(x => proof(x, base)).join('')}</div>`;
    drawer.showModal();
    drawer.scrollTop = 0;
}

function codePage() {
    pane.innerHTML = `<div class="stack">${data.changes.map(c =>
        `<section class="panel section"><code class="wrap">${esc(c.path)}</code>${patch(c)}</section>`).join('') ||
        '<div class="panel section">Фрагменты изменений не приложены. Исходники доступны в карточках мутаций.</div>'}
        ${link('data-tab="matrix"', 'Все мутации')}</div>`;
}

function runDetails(side, name) {
    if (!side) return `<section class="section"><h3>${name}</h3><p>Нет отчёта</p></section>`;
    const r = side.run, c = side.counts;
    return `<section class="section"><h3>${name}</h3>
        ${fields({ 'Версия': r.version, 'Ревизия': r.revision ?? 'Не указана', 'Выборка': r.scope,
            'Статус': r.status, 'Pipeline': r.pipeline, 'Job': r.job, 'SDK': r.sdk, 'Среда': r.runtime,
            'Вариант': r.variant, 'Всего': r.count, 'Пойманы': c?.Killed, 'Выжили': c?.Survived,
            'Без покрытия': c?.NoCoverage, 'Пропущены': c?.Skipped, 'Невалидны': c?.Invalid,
            'Без вывода': c?.Inconclusive, 'Время, с': r.elapsedSeconds,
            'Параметры': Array.isArray(r.options) ? r.options.join(' ') : r.options,
            'SHA-256': r.sha256 })}</section>`;
}

function fileResult({ state, counts }) {
    if (!counts) {
        const label = { Unknown: 'Нет данных', Unselected: 'Не проверен', MissingClass: 'Нет байткода',
            Unresolved: 'Нет точной привязки', Empty: 'Нет мутаций' };
        return badge(label[state], state === 'Empty' ? 'muted' : 'uncertain');
    }
    const other = counts.total - (counts.Killed ?? 0) - (counts.Survived ?? 0) - (counts.NoCoverage ?? 0);
    return [badge('Мутаций ' + counts.total, 'muted'),
        counts.Killed && badge('Пойманы ' + counts.Killed, 'positive'),
        counts.Survived && badge('Выжили ' + counts.Survived, 'warning'),
        counts.NoCoverage && badge('Без покрытия ' + counts.NoCoverage, 'uncertain'),
        other && badge('Без вывода ' + other, 'muted')].filter(Boolean).join(' ');
}

function fileList(label, files) {
    if (!files.length) return '';
    const rows = files.map(entry =>
        `<div class="record"><code>${esc(entry.path)}</code><div>${fileResult(entry)}</div></div>`);
    return `<section class="section"><h3>${label} · ${files.length}</h3>${rows.join('')}</section>`;
}

function sourcesPage() {
    pane.innerHTML = `<div class="stack"><section class="panel section">
        <h2>${data.explore ? 'Архивные отчёты' : 'Снимок двух ревизий'}</h2>
        <p>${data.explore ? 'Разбор сохранённых данных без подтверждения текущих ревизий.' :
            'SHA из моделей сверены с переданной парой. Перед публикацией проверьте актуальность обеих веток.'}
        Доли рассчитаны по парам с результатом Killed, Survived или NoCoverage с обеих сторон.
        Выжившая мутация требует проверки. Точечные эксперименты не изменяют статусы движка.</p></section>
        ${modules.map(m => `<section class="panel"><div class="panelhead">
        <h2>${esc(m.name)} · ${source(m).engine}</h2>${badge(moduleStates[m.status])}</div>
        ${m.issues.length || m.unmapped.length ? `<pre class="section">${esc([...m.issues, ...m.unmapped].join('\n'))}</pre>` : ''}
        ${fileList('Новые файлы', m.files.added)}
        ${fileList('Только в выборке ' + base, m.files.base)}
        ${fileList('Только в выборке ' + head, m.files.head)}
        <div class="twocol">${runDetails(m.base, base)}${runDetails(m.head, head)}</div></section>`).join('')}</div>`;
}

function show(next, key = 'all', mod = -1) {
    tab = next;
    filter = key;
    moduleId = mod;
    query = '';
    page = 0;
    $('title').textContent = sections[tab][2];
    menu();
    ({ home: overview, matrix, code: codePage, sources: sourcesPage })[tab]();
    pane.focus({ preventScroll: true });
    window.scrollTo(0, 0);
}

document.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button) return;
    const d = button.dataset;
    if (button.id === 'theme') {
        document.documentElement.classList.toggle('light');
        menu();
    } else if (d.tab) show(d.tab);
    else if (d.kind) show('matrix', d.kind);
    else if (d.module != null) show('matrix', 'all', Number(d.module));
    else if (d.open != null) details(Number(d.open));
    else if (d.close != null) drawer.close();
    else if (d.step) {
        active = (active + Number(d.step) + focus.length) % focus.length;
        overview();
        pane.querySelector(`[data-step="${d.step}"]`).focus({ preventScroll: true });
    } else if (d.page) {
        page += Number(d.page);
        list();
        window.scrollTo(0, 0);
    }
});
pane.addEventListener('input', ({ target }) => {
    if (target.id === 'query') query = target.value;
    else if (target.id === 'kind') filter = target.value;
    else if (target.id === 'group') moduleId = Number(target.value);
    else return;
    page = 0;
    list();
});
const ref = (name, sha) => `<span>${icon('branch')}${name}${sha ? `<code>${sha.slice(0, 7)}</code>` : ''}</span>`;
$('subtitle').innerHTML = `<div class="refs">${ref(base, data.base)}${icon('arrow')}${ref(head, data.head)}</div>`;
$('runCount').textContent = data.explore ? 'Архивные данные' : `${data.base.slice(0, 7)} → ${data.head.slice(0, 7)}`;
$('actions').innerHTML = `<button class="quiet" data-tab="sources">${icon('source')}
    ${data.explore ? 'Архив · без нового прогона' : 'Условия проверки'}</button>`;
show('home');
