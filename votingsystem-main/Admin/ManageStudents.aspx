<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ManageStudents.aspx.cs" Inherits="STIVotingSystem.Admin.ManageStudents" %>
<%@ Register Src="~/Controls/AdminSidebar.ascx" TagPrefix="uc" TagName="AdminSidebar" %>
<%@ Register Src="~/Controls/AdminHeader.ascx" TagPrefix="uc" TagName="AdminHeader" %>

<!DOCTYPE html>
<html>
<head runat="server">
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Student Voter Registry | STI Voting System</title>
    <link href="../Content/shared-theme.css?v=20261201-motion-1" rel="stylesheet" />
    <script src="../Content/UIMotion.js?v=20261201-1" defer></script>
    <link href="../Content/Style.css?v=20261112-2" rel="stylesheet" />
    <link href="../Content/Admin.css?v=20261201-sidebar-1" rel="stylesheet" />
    <link href="../Content/AdminTheme.css?v=20261126-type-2" rel="stylesheet" />
    <link href="../Content/AdminHeader.css?v=20261126-1" rel="stylesheet" />
    <link href="../Content/ManageStudents.css?v=20261126-stats-1" rel="stylesheet" />
</head>
<body class="admin-portal admin-manage-students">
    <form id="form1" runat="server" enctype="multipart/form-data">
        <div class="admin-layout">

            <uc:AdminSidebar runat="server" />

            <main class="admin-main">
                <uc:AdminHeader runat="server" SearchMode="students" SearchSubject="students" SearchId="studentSearch" HelpId="adminHeaderHelp"
                    HelpText="Quick search filters the student registry by name, student ID, program, year, email, or displayed status. Clear the field to restore all rows. Register, import, edit, and delete continue to use the existing forms and confirmations." />
                <div class="card">
                    <div class="page-head registry-head">
                        <div class="page-head-text">
                            <p class="page-eyebrow">STI Commission on Elections</p>
                            <h1 class="page-title">Student Voter Registry</h1>
                            <p class="page-description">Register students, manage voter access, and keep the official voter list up to date for the current election.</p>
                        </div>
                        <div class="page-actions">
                            <a href="ManageStudents.aspx" class="btn btn-secondary">Refresh Table</a>
                            <button type="button" id="btnBulkImport" class="btn btn-secondary"
                                    onclick="openImportModal(true)">Bulk Import (CSV/Excel)</button>
                            <button type="button" id="btnRegisterStudent" class="btn"
                                    onclick="openRegisterModal(true)">Register New Student</button>
                        </div>
                    </div>

                    <asp:Label ID="lblMessage" runat="server" CssClass="message" Visible="false" role="status" />

                    <section class="student-statistics" aria-label="Student registry statistics">
                        <article class="student-stat position-metric">
                            <div class="student-stat-heading">
                                <h2>Registered Students</h2>
                                <svg class="student-stat-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
                                    <path d="M9 8H3v14h18V8h-6M9 3h6v8H9z" />
                                    <circle cx="8" cy="14" r="1.5" />
                                    <path d="M5.5 19v-.5a2.5 2.5 0 0 1 5 0v.5M14 14h4m-4 4h4" />
                                </svg>
                            </div>
                            <div class="student-stat-value">
                                <strong><%: RegisteredStudentCount.ToString("N0") %></strong>
                                <span class="student-stat-share" title="Share of registered students"><%: StudentShare(RegisteredStudentCount) %>%</span>
                            </div>
                            <div class="student-stat-track" aria-hidden="true"><span style="width: <%: StudentShare(RegisteredStudentCount) %>%"></span></div>
                        </article>
                        <article class="student-stat position-metric student-stat-active">
                            <div class="student-stat-heading">
                                <h2>Active Students</h2>
                                <svg class="student-stat-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
                                    <circle cx="9" cy="6" r="3" />
                                    <path d="M12 13H7a4 4 0 0 0-4 4v2h7m3-3 3 3 6-6" />
                                </svg>
                            </div>
                            <div class="student-stat-value">
                                <strong><%: ActiveStudentCount.ToString("N0") %></strong>
                                <span class="student-stat-share" title="Share of registered students"><%: StudentShare(ActiveStudentCount) %>%</span>
                            </div>
                            <div class="student-stat-track" aria-hidden="true"><span style="width: <%: StudentShare(ActiveStudentCount) %>%"></span></div>
                        </article>
                        <article class="student-stat position-metric student-stat-inactive">
                            <div class="student-stat-heading">
                                <h2>Inactive Students</h2>
                                <svg class="student-stat-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
                                    <circle cx="12" cy="12" r="10" />
                                    <path d="M12 6v6l4 2" />
                                </svg>
                            </div>
                            <div class="student-stat-value">
                                <strong><%: InactiveStudentCount.ToString("N0") %></strong>
                                <span class="student-stat-share" title="Share of registered students"><%: StudentShare(InactiveStudentCount) %>%</span>
                            </div>
                            <div class="student-stat-track" aria-hidden="true"><span style="width: <%: StudentShare(InactiveStudentCount) %>%"></span></div>
                        </article>
                    </section>

                    <h2 class="section-title">Registered Students</h2>
                    <p class="muted">"Voted" refers to the current (latest) election.</p>
                    <div class="table-wrap">
                        <asp:GridView ID="gvStudents" runat="server" AutoGenerateColumns="false" CssClass="grid"
                                      OnRowCommand="gvStudents_RowCommand" EmptyDataText="No students registered yet.">
                            <Columns>
                                <asp:BoundField DataField="StudentID" HeaderText="Student ID" />
                                <asp:BoundField DataField="FullName" HeaderText="Name" />
                                <asp:BoundField DataField="Program" HeaderText="Program" />
                                <asp:BoundField DataField="YearLevel" HeaderText="Year" />
                                <asp:BoundField DataField="Email" HeaderText="Email" />
                                <asp:BoundField DataField="Active" HeaderText="Active" />
                                <asp:BoundField DataField="Voted" HeaderText="Voted" />
                                <asp:TemplateField HeaderText="Actions">
                                    <ItemTemplate>
                                        <asp:Button ID="btnEdit" runat="server" Text="Edit" CommandName="EditRow"
                                                    CommandArgument='<%# Eval("StudentID") %>' CssClass="btn btn-sm btn-secondary" />
                                        <asp:Button ID="btnDelete" runat="server" Text="Delete" CommandName="DeleteRow"
                                                    CommandArgument='<%# Eval("StudentID") %>' CssClass="btn btn-sm btn-danger"
                                                    OnClientClick="return confirm('Are you sure you want to delete this student?');" />
                                    </ItemTemplate>
                                </asp:TemplateField>
                            </Columns>
                        </asp:GridView>
                    </div>
                </div>

                <!-- Register New Student modal -->
                <div class="student-modal-overlay" id="registerModal" aria-hidden="true">
                    <div class="student-modal" role="dialog" aria-modal="true" aria-labelledby="studentModalTitle">
                        <div class="student-modal-head">
                            <div class="student-modal-heading">
                                <p class="modal-eyebrow">Student Voter Registry</p>
                                <h2 class="modal-title" id="studentModalTitle">
                                    <asp:Label ID="lblFormTitle" runat="server" Text="Register New Student" />
                                </h2>
                            </div>
                            <button type="button" class="student-modal-close" aria-label="Close registration form"
                                    onclick="closeRegisterModal()">&times;</button>
                        </div>

                        <div class="student-modal-body">
                            <asp:Label ID="lblModalMessage" runat="server" CssClass="message" Visible="false" role="alert" />
                            <div id="studentClientValidation" class="message message-error" role="alert" hidden></div>

                            <div class="admin-form-grid">
                                <div class="field">
                                    <label for="txtStudentID">Student ID <span class="req" aria-hidden="true">*</span></label>
                                    <asp:TextBox ID="txtStudentID" runat="server" MaxLength="20" CssClass="form-control"
                                                 aria-required="true" />
                                </div>

                                <div class="field">
                                    <label for="txtFullName">Full Name <span class="req" aria-hidden="true">*</span></label>
                                    <asp:TextBox ID="txtFullName" runat="server" MaxLength="150" CssClass="form-control"
                                                 aria-required="true" />
                                </div>

                                <div class="field">
                                    <label for="txtPassword">Password <span class="req" aria-hidden="true">*</span></label>
                                    <asp:TextBox ID="txtPassword" runat="server" TextMode="Password" MaxLength="100" CssClass="form-control"
                                                 placeholder="Enter new password" autocomplete="new-password" aria-required="true" />
                                    <span class="field-hint">Enter a new password to reset it. Leave blank when editing to keep the current password. Existing passwords cannot be displayed.</span>
                                </div>

                                <div class="field">
                                    <label for="txtProgram">Program / Course</label>
                                    <asp:TextBox ID="txtProgram" runat="server" MaxLength="100" CssClass="form-control" />
                                </div>

                                <div class="field">
                                    <label for="txtYearLevel">Year Level</label>
                                    <asp:TextBox ID="txtYearLevel" runat="server" MaxLength="20" CssClass="form-control" />
                                </div>

                                <div class="field">
                                    <label for="txtEmail">Email</label>
                                    <asp:TextBox ID="txtEmail" runat="server" MaxLength="100" CssClass="form-control" />
                                </div>
                            </div>

                            <div class="form-row">
                                <asp:CheckBox ID="chkActive" runat="server" Text="Active (can log in and vote)" Checked="true" />
                            </div>

                            <asp:HiddenField ID="hdnStudentID" runat="server" Value="" />
                            <asp:HiddenField ID="hdnModalOpen" runat="server" Value="0" />
                        </div>

                        <div class="student-modal-foot">
                            <asp:Button ID="btnCancelEdit" runat="server" Text="Cancel" CssClass="btn btn-secondary"
                                        OnClick="btnCancelEdit_Click" OnClientClick="closeRegisterModal(); return false;" />
                            <asp:Button ID="btnSaveStudent" runat="server" Text="Save Student" CssClass="btn"
                                        OnClick="btnSaveStudent_Click" OnClientClick="return validateStudentForm();" />
                        </div>
                    </div>
                </div>

                <!-- Bulk Import modal -->
                <div class="student-modal-overlay" id="importModal" aria-hidden="true">
                    <div class="student-modal student-modal-sm" role="dialog" aria-modal="true" aria-labelledby="importModalTitle">
                        <div class="student-modal-head">
                            <div class="student-modal-heading">
                                <p class="modal-eyebrow">Student Voter Registry</p>
                                <h2 class="modal-title" id="importModalTitle">Bulk Import Students</h2>
                            </div>
                            <button type="button" class="student-modal-close" aria-label="Close bulk import"
                                    onclick="closeImportModal()">&times;</button>
                        </div>

                        <div class="student-modal-body">
                            <p class="modal-help">Upload a CSV file to register multiple students at once. Excel workbooks must be saved as CSV first.</p>

                            <asp:Label ID="lblImportMessage" runat="server" CssClass="message" Visible="false" role="alert" />
                            <div id="importClientValidation" class="message message-error" role="alert" hidden></div>

                            <div class="field">
                                <label for="fuImport">CSV file</label>
                                <asp:FileUpload ID="fuImport" runat="server" CssClass="form-control" accept=".csv,text/csv" />
                            </div>

                            <div class="import-hint">
                                <strong>Expected columns</strong>
                                <span>Student ID, Full Name, Password, Program / Course, Year Level, Email, Active.</span>
                                <span>One student per row. A header row is optional. Set Active to Yes or No (blank defaults to Yes).</span>
                            </div>

                            <asp:HiddenField ID="hdnImportOpen" runat="server" Value="0" />
                        </div>

                        <div class="student-modal-foot">
                            <button type="button" class="btn btn-secondary" onclick="closeImportModal()">Cancel</button>
                            <asp:Button ID="btnImport" runat="server" Text="Import Students" CssClass="btn"
                                        OnClick="btnImport_Click" OnClientClick="return prepareImportSubmit();" />
                        </div>
                    </div>
                </div>
            </main>
        </div>
    </form>

    <script>
        (function () {
            'use strict';

            var body = document.body;
            var registerModal = document.getElementById('registerModal');
            var importModal = document.getElementById('importModal');
            var registerTrigger = null;
            var importTrigger = null;
            var studentSubmitting = false;
            var importSubmitting = false;

            function byId(id) {
                return document.getElementById(id);
            }

            function val(id) {
                var el = byId(id);
                return el ? el.value : '';
            }

            function trim(value) {
                return (value || '').replace(/^\s+|\s+$/g, '');
            }

            function setHidden(id, value) {
                var el = byId(id);
                if (el) { el.value = value; }
            }

            function isOpen(overlay) {
                return !!overlay && overlay.classList.contains('open');
            }

            function lockBody() {
                if (isOpen(registerModal) || isOpen(importModal)) {
                    body.classList.add('student-modal-open');
                } else {
                    body.classList.remove('student-modal-open');
                }
            }

            function openModal(overlay) {
                if (!overlay) { return; }
                overlay.classList.add('open');
                overlay.setAttribute('aria-hidden', 'false');
                lockBody();
            }

            function closeModal(overlay) {
                if (!overlay) { return; }
                overlay.classList.remove('open');
                overlay.setAttribute('aria-hidden', 'true');
                lockBody();
            }

            function focusFirst(modal, preferredId) {
                var preferred = byId(preferredId);
                if (preferred && !preferred.disabled) {
                    preferred.focus();
                    return;
                }
                var focusable = modal.querySelector('input:not([type="hidden"]):not([disabled]), select, textarea, button');
                if (focusable) { focusable.focus(); }
            }

            function clearClientValidation() {
                var box = byId('studentClientValidation');
                if (box) {
                    box.hidden = true;
                    box.innerHTML = '';
                }
                if (!registerModal) { return; }
                var fields = registerModal.querySelectorAll('.field-error');
                for (var i = 0; i < fields.length; i++) {
                    fields[i].classList.remove('field-error');
                    fields[i].removeAttribute('aria-invalid');
                }
            }

            function resetRegisterForm() {
                var fieldIds = ['txtStudentID', 'txtFullName', 'txtPassword', 'txtProgram', 'txtYearLevel', 'txtEmail'];
                for (var i = 0; i < fieldIds.length; i++) {
                    var field = byId(fieldIds[i]);
                    if (field) { field.value = ''; }
                }

                var idField = byId('txtStudentID');
                if (idField) {
                    idField.disabled = false;
                    idField.readOnly = false;
                    idField.classList.remove('is-readonly');
                }

                var active = byId('chkActive');
                if (active) { active.checked = true; }

                setHidden('hdnStudentID', '');
                setHidden('hdnModalOpen', '0');

                var title = byId('lblFormTitle');
                if (title) { title.textContent = 'Register New Student'; }

                var save = byId('btnSaveStudent');
                if (save) {
                    save.value = 'Save Student';
                    save.removeAttribute('aria-disabled');
                }

                var cancel = byId('btnCancelEdit');
                if (cancel) { cancel.disabled = false; }

                var serverMessage = byId('lblModalMessage');
                if (serverMessage) { serverMessage.style.display = 'none'; }

                clearClientValidation();
                studentSubmitting = false;
            }

            function openRegisterModal(reset) {
                if (reset !== false) { resetRegisterForm(); }
                registerTrigger = document.activeElement;
                openModal(registerModal);

                var idField = byId('txtStudentID');
                var isEdit = trim(val('hdnStudentID')) !== '';
                if (idField) {
                    idField.disabled = false;
                    idField.readOnly = isEdit;
                    if (isEdit) {
                        idField.classList.add('is-readonly');
                    } else {
                        idField.classList.remove('is-readonly');
                    }
                }
                focusFirst(registerModal, isEdit ? 'txtFullName' : 'txtStudentID');
            }

            function closeRegisterModal() {
                closeModal(registerModal);
                resetRegisterForm();

                var target = registerTrigger && registerTrigger !== body ? registerTrigger : byId('btnRegisterStudent');
                if (target && typeof target.focus === 'function') { target.focus(); }
            }

            function showClientValidation(messages, firstField) {
                var box = byId('studentClientValidation');
                if (!box) { return; }

                box.innerHTML = '';
                var heading = document.createElement('strong');
                heading.textContent = 'Please fix the following:';
                box.appendChild(heading);

                var list = document.createElement('ul');
                for (var i = 0; i < messages.length; i++) {
                    var item = document.createElement('li');
                    item.textContent = messages[i];
                    list.appendChild(item);
                }
                box.appendChild(list);
                box.hidden = false;

                if (firstField) { firstField.focus(); }
            }

            function validateStudentForm() {
                if (studentSubmitting) { return false; }
                clearClientValidation();

                var idField = byId('txtStudentID');
                var nameField = byId('txtFullName');
                var passField = byId('txtPassword');
                var emailField = byId('txtEmail');
                var isEdit = trim(val('hdnStudentID')) !== '';
                var messages = [];
                var firstField = null;

                function add(field, message) {
                    if (field) {
                        field.classList.add('field-error');
                        field.setAttribute('aria-invalid', 'true');
                        if (!firstField) { firstField = field; }
                    }
                    messages.push(message);
                }

                if (!trim(val('txtStudentID'))) { add(idField, 'Student ID is required.'); }
                if (!trim(val('txtFullName'))) { add(nameField, 'Full name is required.'); }
                if (!isEdit && !trim(val('txtPassword'))) { add(passField, 'Password is required for a new student.'); }

                var email = trim(val('txtEmail'));
                if (email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
                    add(emailField, 'Enter a valid email address.');
                }

                if (messages.length > 0) {
                    showClientValidation(messages, firstField);
                    return false;
                }

                studentSubmitting = true;
                var save = byId('btnSaveStudent');
                if (save) {
                    save.value = 'Saving\u2026';
                    save.setAttribute('aria-disabled', 'true');
                }
                var cancel = byId('btnCancelEdit');
                if (cancel) { cancel.disabled = true; }
                return true;
            }

            function resetImportForm() {
                var file = byId('fuImport');
                if (file) { file.value = ''; }

                var serverMessage = byId('lblImportMessage');
                if (serverMessage) { serverMessage.style.display = 'none'; }

                var clientMessage = byId('importClientValidation');
                if (clientMessage) {
                    clientMessage.hidden = true;
                    clientMessage.innerHTML = '';
                }

                setHidden('hdnImportOpen', '0');

                var btn = byId('btnImport');
                if (btn) {
                    btn.value = 'Import Students';
                    btn.removeAttribute('aria-disabled');
                }

                importSubmitting = false;
            }

            function openImportModal(reset) {
                if (reset !== false) { resetImportForm(); }
                importTrigger = document.activeElement;
                openModal(importModal);
                focusFirst(importModal, 'fuImport');
            }

            function closeImportModal() {
                closeModal(importModal);
                resetImportForm();

                var target = importTrigger && importTrigger !== body ? importTrigger : byId('btnBulkImport');
                if (target && typeof target.focus === 'function') { target.focus(); }
            }

            function prepareImportSubmit() {
                if (importSubmitting) { return false; }

                var clientMessage = byId('importClientValidation');
                if (clientMessage) {
                    clientMessage.hidden = true;
                    clientMessage.innerHTML = '';
                }

                var file = byId('fuImport');
                if (!file || !file.files || file.files.length === 0) {
                    if (clientMessage) {
                        clientMessage.textContent = 'Choose a CSV file to import.';
                        clientMessage.hidden = false;
                    }
                    if (file) { file.focus(); }
                    return false;
                }

                if (!/\.csv$/i.test(file.files[0].name)) {
                    if (clientMessage) {
                        clientMessage.textContent = 'Only .csv files are supported. Save the Excel workbook as CSV first.';
                        clientMessage.hidden = false;
                    }
                    file.focus();
                    return false;
                }

                importSubmitting = true;
                var btn = byId('btnImport');
                if (btn) {
                    btn.value = 'Importing\u2026';
                    btn.setAttribute('aria-disabled', 'true');
                }
                return true;
            }

            function trapFocus(overlay, event) {
                if (event.key !== 'Tab') { return; }
                var focusable = overlay.querySelectorAll('a[href], button:not([disabled]), input:not([type="hidden"]):not([disabled]), select:not([disabled]), textarea:not([disabled])');
                if (focusable.length === 0) { return; }

                var first = focusable[0];
                var last = focusable[focusable.length - 1];
                if (event.shiftKey && document.activeElement === first) {
                    event.preventDefault();
                    last.focus();
                } else if (!event.shiftKey && document.activeElement === last) {
                    event.preventDefault();
                    first.focus();
                }
            }

            document.addEventListener('keydown', function (event) {
                if (event.key === 'Escape') {
                    if (isOpen(registerModal)) {
                        event.preventDefault();
                        closeRegisterModal();
                    } else if (isOpen(importModal)) {
                        event.preventDefault();
                        closeImportModal();
                    }
                    return;
                }

                if (isOpen(registerModal)) { trapFocus(registerModal, event); }
                else if (isOpen(importModal)) { trapFocus(importModal, event); }

                if (event.key === 'Enter' && isOpen(registerModal)
                    && event.target && event.target.tagName === 'INPUT' && event.target.type !== 'checkbox') {
                    event.preventDefault();
                    var save = byId('btnSaveStudent');
                    if (save) { save.click(); }
                }
            });

            if (registerModal) {
                registerModal.addEventListener('mousedown', function (event) {
                    if (event.target === registerModal) { closeRegisterModal(); }
                });
            }

            if (importModal) {
                importModal.addEventListener('mousedown', function (event) {
                    if (event.target === importModal) { closeImportModal(); }
                });
            }

            var clearableFields = ['txtStudentID', 'txtFullName', 'txtPassword', 'txtEmail'];
            for (var i = 0; i < clearableFields.length; i++) {
                (function (field) {
                    if (!field) { return; }
                    field.addEventListener('input', function () {
                        field.classList.remove('field-error');
                        field.removeAttribute('aria-invalid');
                    });
                })(byId(clearableFields[i]));
            }

            window.addEventListener('pageshow', function () {
                studentSubmitting = false;
                importSubmitting = false;

                var save = byId('btnSaveStudent');
                if (save) {
                    save.value = trim(val('hdnStudentID')) !== '' ? 'Save Changes' : 'Save Student';
                    save.removeAttribute('aria-disabled');
                }

                var cancel = byId('btnCancelEdit');
                if (cancel) { cancel.disabled = false; }

                var importBtn = byId('btnImport');
                if (importBtn) {
                    importBtn.value = 'Import Students';
                    importBtn.removeAttribute('aria-disabled');
                }
            });

            window.openRegisterModal = openRegisterModal;
            window.closeRegisterModal = closeRegisterModal;
            window.openImportModal = openImportModal;
            window.closeImportModal = closeImportModal;
            window.validateStudentForm = validateStudentForm;
            window.prepareImportSubmit = prepareImportSubmit;

            if (val('hdnModalOpen') === '1') {
                openRegisterModal(false);
            } else if (val('hdnImportOpen') === '1') {
                openImportModal(false);
            }
        })();
    </script>
</body>
</html>

