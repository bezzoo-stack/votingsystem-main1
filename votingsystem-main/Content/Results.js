/* Page-local card adapter: preserve shared Quick Search/Help and Refresh behavior.
   Vote shares are bound by the original position-total calculation on the server. */
(function () {
    'use strict';
    var refresh = document.getElementById('lnkRefreshResults');
    if (refresh) {
        refresh.addEventListener('click', function (ev) {
            var election = document.getElementById('ddlElection');
            var viewButton = document.getElementById('btnViewResults');
            if (election && viewButton && election.value !== '0') {
                ev.preventDefault();
                viewButton.click();
            }
        });
    }
    Array.prototype.forEach.call(document.querySelectorAll('.result-photo img'), function (image) {
        function fallback() { image.hidden = true; }
        image.addEventListener('error', fallback);
        if (image.complete && !image.naturalWidth) fallback();
    });
    var search = document.getElementById('adminQuickSearch');
    if (!search) return;
    // Runs after the unchanged shared handler (both scripts are deferred in order).
    // Its summary filtering remains intact; only the former table rows need adapting.
    search.addEventListener('input', function () {
        var query = search.value.trim().toLowerCase(), total = 0, count = 0;
        Array.prototype.forEach.call(document.querySelectorAll('.result-position'), function (position) {
            var heading = position.querySelector('h3').textContent.toLowerCase(), visible = 0;
            Array.prototype.forEach.call(position.querySelectorAll('.result-candidate'), function (candidate) {
                var match = !query || (heading + ' ' + candidate.querySelector('.result-identity').textContent.toLowerCase()).indexOf(query) !== -1;
                candidate.hidden = !match;
                total++;
                if (match) { count++; visible++; }
            });
            position.hidden = !!query && !visible;
        });
        var feedback = document.querySelector('[data-header-feedback]');
        if (total && feedback) {
            feedback.hidden = !query;
            feedback.textContent = count ? count + ' matching candidate' + (count === 1 ? '' : 's') + ' shown.'
                : 'No matching records. Clear Quick search to show all records.';
        }
    });
})();
