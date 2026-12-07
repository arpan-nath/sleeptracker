// Contenu et classes repris de Views/Home/Privacy.cshtml ; aucune politique distincte pour React.
import { useI18n } from '../i18n/context'
import { appRoutes, followLink } from '../router'
import { usePageStyles } from '../usePageStyles'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/privacy.css?inline'
const sections = [["st-privacy-data", "What we store"], ["st-privacy-use", "What it is used for"], ["st-privacy-third", "What goes to third parties"], ["st-privacy-cookies", "Cookies and local storage"], ["st-privacy-delete", "When you delete your account"], ["st-privacy-rights", "Your rights"]] as const
const rows = [["Account and profile", "Email address, password (stored hashed), date of birth, time zone, nightly sleep goal and personal goal.", "Signing you in, setting “today” in your time zone and scoring your nights against your goal."], ["Preferences", "Preferred language and theme.", "Showing the app the way you chose."], ["Two-factor authentication", "Authenticator key and recovery codes, only if you turn it on.", "Protecting your sign-in."], ["Nights", "Bedtime, wake time, time to fall asleep, awakenings, quality, how rested you feel, and your notes.", "Calculating your Sleep Score and showing your trends."], ["Habits", "Caffeine, alcohol, screen time, exercise, stress, naps, and your notes.", "Relating your habits to your sleep."], ["Scores", "Sleep Score of each night and its detail.", "Your dashboard and your reports."], ["Reports", "Period, scores, recommendations and PDF file.", "The reports you generate, and sending one by email when you ask."], ["Credits and orders", "Credit transactions, package bought, amount and payment status. If you sign up with an invitation, we record the referral and its reward status.", "Your credit balance and purchase history."], ["Comments and likes", "Your comments and “likes” on articles and equipment.", "Showing your contributions."], ["Writer application", "Motivation and CV, only if you apply. The CV is deleted once an administrator decides. As a writer, the articles you write.", "Reviewing your application, then publishing your articles."], ["Activity log", "Successful sign-ins and sign-outs, account and content changes, report and purchase operations, and days of authenticated activity. Article view counters are anonymous.", "Security and traceability."]] as const
export default function Privacy({ publicMode }: { publicMode: boolean }) {
 const { t } = useI18n()
 usePageStyles(css)
 return (
<div className="container-xxl st-privacy">
    <header className="st-privacy__head">
        <h1 className="st-privacy__title">{t("Privacy policy")}</h1>
        <p className="st-privacy__lead">{t("Your sleep data is personal. Here is what SleepTrack stores, why, and what you can do with it.")}</p>
        <p className="st-privacy__note">{t("This page is informative: SleepTrack is a school project and this text is not legal advice.")}</p>
    </header>

    <div className="row g-4">
        <nav className="col-12 col-lg-3" aria-labelledby="st-privacy-toc">
            <div className="st-privacy__toc">
                <h2 className="st-privacy__toc-title" id="st-privacy-toc">{t("On this page")}</h2>
                <ul className="list-unstyled mb-0">
                    {sections.map(([id, title]) => <li key={id}><a href={`#${id}`}>{t(title)}</a></li>)}
                </ul>
            </div>
        </nav>

        <div className="col-12 col-lg-9 st-privacy__body">

            <section aria-labelledby="st-privacy-data">
                <h2 className="st-privacy__h2" id="st-privacy-data">{t(sections[0][1])}</h2>
                <p>{t("Only what the features need, linked to your account. Visitors without an account leave no data, apart from the cookies below.")}</p>

                <div className="st-privacy__card">
                    <table className="st-privacy__table">
                        <caption className="visually-hidden">{t("Data stored for each account")}</caption>
                        <thead>
                        <tr>
                            <th scope="col">{t("Data")}</th>
                            <th scope="col">{t("What is stored")}</th>
                            <th scope="col">{t("Used for")}</th>
                        </tr>
                        </thead>
                        <tbody>
                        {rows.map(([name, stored, use]) => <tr key={name}><th scope="row">{t(name)}</th><td><span className="st-privacy__cell-label" aria-hidden="true">{t('What is stored')}</span>{t(stored)}</td><td><span className="st-privacy__cell-label" aria-hidden="true">{t('Used for')}</span>{t(use)}</td></tr>)}
                        </tbody>
                    </table>
                </div>
            </section>

            <section aria-labelledby="st-privacy-use">
                <h2 className="st-privacy__h2" id="st-privacy-use">{t(sections[1][1])}</h2>
                <ul className="st-privacy__list">
                    <li>{t("Calculating your Sleep Score and showing your trends.")}</li>
                    <li>{t("Generating the reports you request with your credits.")}</li>
                    <li>{t("Sending the emails you ask for: password reset, a report sent by email or a weekly summary you enable in Reports.")}</li>
                    <li>{t("Keeping your account secure.")}</li>
                </ul>
                <p className="st-privacy__callout">
                    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                         strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                        <circle cx="12" cy="12" r="9"/><path d="M12 8v4"/><path d="M12 16h.01"/>
                    </svg>
                    <span>{t("The Sleep Score is a tracking tool. It is never a medical diagnosis.")}</span>
                </p>
            </section>

            <section aria-labelledby="st-privacy-third">
                <h2 className="st-privacy__h2" id="st-privacy-third">{t(sections[2][1])}</h2>
                <p>{t("Three services receive data, each only what its task needs.")}</p>
                <dl className="st-privacy__card st-privacy__defs">
                    <div>
                        <dt>Stripe <span className="st-privacy__role">{t("Payment")}</span></dt>
                        <dd>{t("When you buy credits, Stripe receives the package and its amount. You enter your card on Stripe's page: SleepTrack never sees or stores it. In this project, payments run in Stripe test mode.")}</dd>
                    </div>
                    <div>
                        <dt>{t("Email server")} <span className="st-privacy__role">{t("Emails")}</span></dt>
                        <dd>{t("Receives your email address and the message, only for the emails you ask for.")}</dd>
                    </div>
                    <div>
                        <dt>{t("AI provider")} <span className="st-privacy__role">{t("Reports and habit links")}</span></dt>
                        <dd>{t("To write a report's text or summarize the links between your habits and your score, it receives only aggregated figures: averages, counts, scores and, for reports, period dates, times and durations. Never your name, your email, your notes or your identifier. The provider is enabled in the app's configuration, for example a model served by Ollama. When none is enabled, nothing is sent: depending on the configuration, reports use a sample text in development or cannot be generated, and habit links keep a text written without AI.")}</dd>
                    </div>
                </dl>
            </section>

            <section aria-labelledby="st-privacy-cookies">
                <h2 className="st-privacy__h2" id="st-privacy-cookies">{t(sections[3][1])}</h2>
                <dl className="st-privacy__card st-privacy__defs st-privacy__defs--compact">
                    <div><dt>{t("Session")}</dt><dd>{t("Keeps you signed in.")}</dd></div>
                    <div><dt>{t("Trusted device")}</dt><dd>{t("Skips the two-factor code, only if you check “Don’t ask again on this device” when signing in.")}</dd></div>
                    <div><dt>{t("Language")}</dt><dd>{t("Remembers the language you chose.")}</dd></div>
                    <div><dt>{t("Form protection")}</dt><dd>{t("Blocks forged requests.")}</dd></div>
                    <div><dt>{t("Theme")}</dt><dd>{t("Remembers light or dark mode, in your browser's local storage.")}</dd></div>
                </dl>
                <p>{t("SleepTrack uses no advertising or analytics cookies.")}</p>
            </section>

            <section aria-labelledby="st-privacy-delete">
                <h2 className="st-privacy__h2" id="st-privacy-delete">{t(sections[4][1])}</h2>
                <div className="row g-3">
                    <div className="col-12 col-md-6">
                        <div className="st-privacy__card h-100">
                            <h3 className="st-privacy__h3">{t("Deleted")}</h3>
                            <p className="mb-0">{t("Account, preferences, nights, habits, scores, reports and their PDF files, comments, likes and writer application.")}</p>
                        </div>
                    </div>
                    <div className="col-12 col-md-6">
                        <div className="st-privacy__card h-100">
                            <h3 className="st-privacy__h3">{t("Kept, with no link to you")}</h3>
                            <p className="mb-0">{t("Orders and credit transactions, for accounting, and the activity log.")}</p>
                        </div>
                    </div>
                </div>
                <p className="st-privacy__aside">{t("If you have written articles, your account cannot be deleted from the app yet: an administrator will help you.")}</p>
            </section>

            
            <section aria-labelledby="st-privacy-rights">
                <h2 className="st-privacy__h2" id="st-privacy-rights">{t(sections[5][1])}</h2>
                <p>{t("From “My data”, you can download all your data as a JSON file at any time, or delete your account. Your password is asked before deletion.")}</p>
                <a className="btn btn-st st-privacy__cta" href={appRoutes.accountData}
                   onClick={publicMode ? undefined : (e) => followLink(e, appRoutes.accountData)}>
                    {t(publicMode ? 'Sign in to manage my data' : 'Open My data')}
                </a>
            </section>
        </div>
    </div>
</div>

 )
}
