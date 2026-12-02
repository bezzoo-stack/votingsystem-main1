(function () {
    'use strict';
    var review = document.getElementById('btnReview');
    var message = document.getElementById('ballotClientMessage');
    if (!review || !message) { return; }

    var positions = document.querySelectorAll('[data-ballot-position]');
    for (var i = 0; i < positions.length; i++) {
        (function (position) {
            var clear = position.querySelector('[data-clear-position]');
            if (!clear) { return; }
            clear.addEventListener('click', function () {
                var choices = position.querySelectorAll('input[name^="sel_"]');
                for (var j = 0; j < choices.length; j++) { choices[j].checked = false; }
                message.hidden = true;
                message.style.display = 'none';
                message.textContent = '';
            });
        })(positions[i]);
    }

    review.addEventListener('click', function (event) {
        var total = 0;
        var error = '';
        for (var i = 0; i < positions.length; i++) {
            var position = positions[i];
            var count = position.querySelectorAll('input[name^="sel_"]:checked').length;
            var maximum = parseInt(position.getAttribute('data-max-votes'), 10);
            total += count;
            if (count > maximum && !error) {
                error = 'You selected too many candidates for ' + position.getAttribute('data-position-name')
                    + '. Max allowed: ' + maximum + '.';
            }
        }
        if (!error && total === 0) { error = 'Select at least one candidate across the ballot.'; }
        message.textContent = error;
        message.hidden = !error;
        message.style.display = error ? 'block' : 'none';
        if (error) { event.preventDefault(); }
        // These are convenience checks only. C# revalidates every submitted ballot.
    });
})();
