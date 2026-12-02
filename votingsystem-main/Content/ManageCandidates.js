/* Candidate-page presentation only. Shared header search and ASP.NET commands
   remain authoritative; this file performs no network requests or data writes. */
(function () {
    'use strict';
    var modal = document.getElementById('candidateModal');
    var add = document.getElementById('btnAddCandidate');
    var name = document.getElementById('txtName');
    var message = document.getElementById('lblMessage');
    var cancelEdit = document.getElementById('btnCancelEdit');
    var cancelAdd = document.getElementById('btnCancelAddCandidate');
    function openModal() {
        modal.showModal();
        document.body.classList.add('candidate-modal-open');
        name.focus();
    }
    function dismissModal() {
        modal.close();
        document.body.classList.remove('candidate-modal-open');
        add.focus();
        if (cancelEdit && !cancelEdit.hidden) cancelEdit.click();
    }
    add.addEventListener('click', function () {
        document.getElementById('hdnCandidateID').value = '0';
        document.getElementById('lblFormTitle').textContent = 'Add Candidate';
        document.getElementById('btnSaveCandidate').value = 'Save Candidate';
        ['ddlElection', 'ddlPosition', 'ddlStudent'].forEach(function (id) { document.getElementById(id).selectedIndex = 0; });
        ['txtName', 'txtProgram', 'txtYearLevel', 'txtParty', 'txtPlatform', 'fuPhoto'].forEach(function (id) { document.getElementById(id).value = ''; });
        document.getElementById('chkActive').checked = true;
        if (cancelEdit) cancelEdit.hidden = true;
        cancelAdd.hidden = false;
        if (message) message.hidden = true;
        openModal();
    });
    document.getElementById('btnCloseCandidateModal').addEventListener('click', dismissModal);
    cancelAdd.addEventListener('click', dismissModal);
    modal.addEventListener('cancel', function (event) { event.preventDefault(); dismissModal(); });
    modal.addEventListener('keydown', function (event) {
        if (event.key === 'Enter' && event.target.tagName === 'INPUT'
            && ['text', 'number', 'email'].indexOf(event.target.type) !== -1) {
            event.preventDefault();
            document.getElementById('btnSaveCandidate').click();
        }
    });
    // The registry now precedes the dialog. If a native control implicitly
    // submits the form, it must not invoke the first record's Edit/Toggle button.
    // Explicit row commands outside the open dialog retain their normal behavior.
    document.getElementById('form1').addEventListener('submit', function (event) {
        if (modal.open && event.submitter && event.submitter.closest('#gvCandidates')) {
            event.preventDefault();
            // Browsers suppress a nested submit while dispatching submit itself.
            // Wait for that dispatch to finish, and honor a dialog cancellation.
            setTimeout(function () {
                if (modal.open) document.getElementById('btnSaveCandidate').click();
            }, 0);
        }
    });
    var search = document.getElementById('adminQuickSearch');
    var rows = Array.prototype.slice.call(document.querySelectorAll('#gvCandidates .candidate-identity')).map(function (identity) { return identity.closest('tr'); });
    function updateCount() {
        document.getElementById('candidateVisibleCount').textContent = rows.filter(function (row) { return !row.hasAttribute('data-quick-search-hidden'); }).length;
    }
    // The shared deferred header script registers its filter first. Count its
    // actual visible rows; do not introduce a second search/filtering policy.
    search.addEventListener('input', updateCount);
    updateCount();
    document.querySelectorAll('.candidate-photo img').forEach(function (image) {
        function fallback() { image.hidden = true; image.parentNode.title = 'No candidate photo available'; }
        image.addEventListener('error', fallback);
        if (image.complete && image.naturalWidth === 0) fallback();
    });
    if (window.candidateModalOpen) {
        if (message) document.getElementById('candidateModalMessage').appendChild(message);
        openModal();
    }
})();
