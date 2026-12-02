/* Presentation-only filtering of rendered data. No postbacks or database writes. */
(function () {
    'use strict';
    var header = document.querySelector('.positions-topbar');
    if (!header || header.dataset.searchMode === 'positions') return; // Retain the original inspector/search/help handlers.
    var main = header.closest('.admin-main');
    var search = header.querySelector('input[type="search"]');
    var feedback = main.querySelector('[data-header-feedback]');
    var help = main.querySelector('[data-header-help]');
    var helpButton = header.querySelector('.position-tool');
    var mode = header.dataset.searchMode;
    function all(selector, root) { return Array.prototype.slice.call((root || main).querySelectorAll(selector)); }
    function text(element) { return element.textContent.toLowerCase(); }
    function show(element, visible) {
        if (visible) element.removeAttribute('data-quick-search-hidden');
        else element.setAttribute('data-quick-search-hidden', '');
    }
    search.addEventListener('keydown', function (event) { if (event.key === 'Enter') event.preventDefault(); });
    search.addEventListener('input', function () {
        var query = search.value.trim().toLowerCase(), count = 0, total = 0;
        function match(element, content) {
            var visible = !query || content.indexOf(query) !== -1;
            show(element, visible);
            total++;
            if (visible) count++;
            return visible;
        }
        // Dashboard searches the existing statistics and election/progress panels.
        if (mode === 'dashboard') {
            all('.stat-box, .dashboard-progress, .meta-box').forEach(function (item) { match(item, text(item)); });
        } else {
            all('table.grid').forEach(function (table) {
                var block = table.closest('.position-block');
                var heading = block ? text(block.querySelector('h3')) : '';
                var rows = all('tr', table).filter(function (row) {
                    // Leave table headings and server-rendered EmptyDataText intact.
                    return !row.querySelector('th') && row.cells.length > 1;
                });
                var visible = 0;
                rows.forEach(function (row) {
                    var content = Array.prototype.map.call(row.cells, function (cell) {
                        // Action buttons are not searchable record fields.
                        return cell.querySelector('input, button, .btn') ? '' : text(cell);
                    }).join(' ');
                    if (match(row, heading + ' ' + content)) visible++;
                });
                if (block) show(block, !query || visible > 0);
            });
            if (mode === 'elections') {
                all('.featured-election').forEach(function (item) { match(item, text(item)); });
            }
            // Results summaries must agree with the filtered candidate/position tables.
            all('.summary-group').forEach(function (group) {
                var position = text(group.querySelector('.summary-position')), visible = 0;
                all('.summary-item', group).forEach(function (item) { if (match(item, position + ' ' + text(item))) visible++; });
                show(group, !query || visible > 0);
            });
        }
        feedback.hidden = !query;
        feedback.textContent = !total ? 'No records are displayed to search. Select an election or open a record where available.'
            : count ? count + ' matching item' + (count === 1 ? '' : 's') + ' shown.' : 'No matching records. Clear Quick search to show all records.';
    });
    helpButton.setAttribute('aria-expanded', 'false');
    helpButton.addEventListener('click', function () {
        help.hidden = !help.hidden;
        help.textContent = helpButton.dataset.help;
        helpButton.setAttribute('aria-expanded', help.hidden ? 'false' : 'true');
    });
})();
