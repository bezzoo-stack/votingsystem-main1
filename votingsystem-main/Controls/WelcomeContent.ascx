<%@ Control Language="C#" AutoEventWireup="true" %>
<%@ Register Src="~/Controls/SiteHeader.ascx" TagPrefix="uc" TagName="SiteHeader" %>
<div class="container home-content">
    <uc:SiteHeader runat="server" />

    <main class="welcome-stage" aria-labelledby="welcomeTitle">
        <section class="card home-card welcome-card">
            <div class="welcome-head">
                <h1 id="welcomeTitle" class="card-title welcome-title">Welcome</h1>
                <p class="welcome-lead">Secure electronic voting system for student elections.</p>
            </div>

            <div class="stat-grid feature-grid">
                <div class="stat-box feature-card">
                    <div class="feature-icon" aria-hidden="true">
                        <svg width="44" height="44" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                             stroke-linecap="round" stroke-linejoin="round" focusable="false">
                            <path d="M12 3l7 3v5c0 4.5-3 8-7 10-4-2-7-5.5-7-10V6l7-3z" />
                            <path d="M9 12l2 2 4-4" />
                        </svg>
                    </div>
                    <div class="stat-value">Secure</div>
                    <div class="stat-label">Password-protected voting</div>
                </div>
                <div class="stat-box feature-card">
                    <div class="feature-icon" aria-hidden="true">
                        <svg width="44" height="44" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                             stroke-linecap="round" stroke-linejoin="round" focusable="false">
                            <rect x="3" y="3" width="18" height="18" rx="3" />
                            <path d="M8 12l2.5 2.5L16 9" />
                        </svg>
                    </div>
                    <div class="stat-value">Simple</div>
                    <div class="stat-label">Student-friendly flow</div>
                </div>
                <div class="stat-box feature-card">
                    <div class="feature-icon" aria-hidden="true">
                        <svg width="44" height="44" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                             stroke-linecap="round" stroke-linejoin="round" focusable="false">
                            <path d="M13 2L4.5 13.5H11l-1 8.5L19.5 10H13V2z" />
                        </svg>
                    </div>
                    <div class="stat-value">Fast</div>
                    <div class="stat-label">Real-time results</div>
                </div>
            </div>

            <div class="welcome-actions">
                <asp:Button ID="btnOpenLogin" runat="server" Text="Log in" CssClass="btn btn-lg" OnClientClick="openLogin(); return false;" />
            </div>
        </section>
    </main>
</div>
