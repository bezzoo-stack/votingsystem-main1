/* Adapt the unchanged shared table search to archive candidate cards only.
   Participation remains the existing privacy-limited student tables. */
(function () {
    'use strict';
    var details = document.getElementById('pnlDetails');
    var search = document.getElementById('adminQuickSearch');
    if (!details || !search) return;
    search.addEventListener('input', function () {
        var query = search.value.trim().toLowerCase(), total = 0, count = 0;
        Array.prototype.forEach.call(details.querySelectorAll('table.grid tr'), function (row) {
            if (row.querySelector('th') || row.cells.length < 2) return;
            total++;
            if (!row.hasAttribute('data-quick-search-hidden')) count++;
        });
        Array.prototype.forEach.call(details.querySelectorAll('.result-position'), function (position) {
            var heading = position.querySelector('h3').textContent.toLowerCase(), visible = 0;
            Array.prototype.forEach.call(position.querySelectorAll('.result-candidate'), function (candidate) {
                var content = heading + ' ' + candidate.querySelector('.result-identity').textContent.toLowerCase();
                var match = !query || content.indexOf(query) !== -1;
                candidate.closest('tr').hidden = !match;
                total++;
                if (match) { count++; visible++; }
            });
            position.hidden = !!query && !visible;
        });
        var feedback = document.querySelector('[data-header-feedback]');
        if (feedback) {
            feedback.hidden = !query;
            feedback.textContent = !total ? 'No records are displayed to search.' : count
                ? count + ' matching item' + (count === 1 ? '' : 's') + ' shown.'
                : 'No matching records. Clear Quick search to show all records.';
        }
    });
})();
