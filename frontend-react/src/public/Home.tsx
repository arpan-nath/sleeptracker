import { useEffect, useRef, useState } from 'react'
import * as anime from 'animejs'
import { useI18n } from '../i18n/context'
import { publicApiFetch } from '../api/apiFetch'
import { appRoutes } from '../router'
import { usePageStyles } from '../usePageStyles'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/home.css?inline'
import nuit22h from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/img/home/nuit-22h.webp'
import nuit03h from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/img/home/nuit-03h.webp'
import nuit07h from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/img/home/nuit-07h.webp'
import { startHomeScene } from './homeScene.js'
const nights = [[23,5,6,50],[22,55,6,40],[23,20,7,5],[23,40,7,15],[23,0,6,45],[22,50,6,30],[23,15,6,55],[23,35,7,10],[23,10,6,50],[22,58,6,42],[23,5,6,55],[23,25,7,0],[23,0,6,48],[23,10,6,55]]
const awakenings = 3, latency = 25
interface HomeData { freeCredits: number; minutesPerAwakening: number; routineWindowDays: number; maxTotalScore: number; maxDurationPoints: number; maxQualityPoints: number; maxRoutinePoints: number; exampleHours: number; exampleMinutes: number; package: { credits: number; priceUsd: number } | null }
// Valeurs standard affichées immédiatement (évite un écran « Chargement… » sur la page d'accueil),
// puis mises à jour en arrière-plan depuis GET /api/home.
const defaultHomeData: HomeData = {
  freeCredits: 10,
  minutesPerAwakening: 5,
  routineWindowDays: 14,
  maxTotalScore: 100,
  maxDurationPoints: 40,
  maxQualityPoints: 30,
  maxRoutinePoints: 30,
  exampleHours: 7,
  exampleMinutes: 5,
  package: { credits: 30, priceUsd: 10 },
}
export default function Home({ publicMode }: { publicMode: boolean }) {
 const { t, lang } = useI18n()
 usePageStyles(css)
 useEffect(() => {
   const font = document.createElement('link'); font.rel='stylesheet'; font.href='https://fonts.googleapis.com/css2?family=Fraunces:opsz,wght@9..144,500&display=swap'; document.head.appendChild(font);
   return () => font.remove()
 },[])
 const root = useRef<HTMLDivElement>(null)
 const [data,setData] = useState<HomeData>(defaultHomeData)
 useEffect(() => { let active=true; publicApiFetch<HomeData>('/api/home').then(d=>{if(active)setData(d)}).catch(()=>{}); return ()=>{active=false} },[])
 const Clock = (h: number,m: number) => lang==='fr' ? `${h}\u00a0h${m ? `\u00a0${String(m).padStart(2,'0')}` : ''}` : new Intl.DateTimeFormat(lang,{hour:'numeric',minute:m ? '2-digit' : undefined}).format(new Date(2000,0,1,h,m))
 const Value = (h: number,m: number) => new Intl.DateTimeFormat(lang,{hour:'numeric',minute:'2-digit'}).format(new Date(2000,0,1,h,m))
 const Iso = (h: number,m: number) => `${String(h).padStart(2,'0')}:${String(m).padStart(2,'0')}`
 const Price = (usd: number) => t('{0} USD', new Intl.NumberFormat(lang,{minimumFractionDigits:Number.isInteger(usd) ? 0 : 2,maximumFractionDigits:2}).format(usd))
 const dashboard = appRoutes.dashboard
 const signUp = '/Identity/Account/Register?returnUrl='+encodeURIComponent(dashboard)
 const logIn = '/Identity/Account/Login?returnUrl='+encodeURIComponent(dashboard)
 const diaryLabel = t('Log of the last {0} nights: bedtime between {1} and {2}, wake-up between {3} and {4}', nights.length,Clock(22,50),Clock(23,40),Clock(6,30),Clock(7,15))
 useEffect(() => {
   if(!root.current) return
   const clock=(h:number) => lang==='fr' ? `${h}\u00a0h` : new Intl.DateTimeFormat(lang,{hour:'numeric'}).format(new Date(2000,0,1,h))
   return startHomeScene(root.current,{lang,nightLabel:t('N-{0}', '{0}'),axis:[21,0,3,6,9].map(clock),nights:nights.map(([h,m,wh,wm])=>[Iso(h,m),Iso(wh,wm)])},anime)
 },[lang,t])
 return (<div ref={root}>
<div className="st-home">
    <div className="st-home__scene" aria-hidden="true" data-st-home-scene>
        <img className="st-home__sky" src={nuit22h} width="1920" height="1080" alt="" fetchPriority="high" data-st-sky="dusk"/>
        <img className="st-home__sky st-home__sky--later" src={nuit03h} width="1920" height="1080" alt="" loading="eager" data-st-sky="night"/>
        <img className="st-home__sky st-home__sky--later" src={nuit07h} width="1920" height="1080" alt="" loading="eager" data-st-sky="dawn"/>
    </div>

    <section className="st-night" aria-labelledby="st-night-title" data-st-night>
        <div className="st-night__stage" aria-hidden="true">
            <div className="st-clock">
                <ol className="st-clock__ticks list-unstyled">
                    {[22,23,0,1,2,3,4,5,6,7].map(h => <li key={h}>{Clock(h,0)}</li>)}
</ol>
                <span className="st-clock__now" data-st-clock><span data-st-clock-text>{Clock(22, 0)}</span></span>
            </div>
        </div>

        <div className="container-xxl st-night__chapters">
            <article className="st-chap st-chap--intro" data-st-chap>
                <h1 className="st-chap__h1" id="st-night-title">
                    <span className="st-mask"><span>{t("One night,")}</span></span>
                    <span className="st-mask"><span>{t("from {0} to {1}.", Clock(22, 0), Clock(7, 0))}</span></span>
                </h1>
                <p className="st-chap__lead" data-st-intro>
                    {t("SleepTrack follows your nights without a sensor: you note a few landmarks, it calculates a score from 0 to 100 and shows you what changes.")}
                </p>
                <div className="st-chap__actions" data-st-intro>
                    {!publicMode ? (<>
                        <a className="btn btn-st btn-lg" href={dashboard}>{t("Open my dashboard")}</a>
                    </>) : (<>
                        <a className="btn btn-st btn-lg" href={signUp}>{t("Start for free")}</a>
                    </>)}
                    <a className="st-chap__link" href="#st-chap-evening">
                        {t("Go through the night")}
                        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 5v14M6 13l6 6 6-6"/></svg>
                    </a>
                </div>
            </article>

            <article className="st-chap" id="st-chap-evening" data-st-chap>
                <h2 className="st-chap__title"><time dateTime={Iso(22, 40)}>{Clock(22, 40)}</time> {t("Before bed")}</h2>
                <p className="st-chap__text">{t("Your day weighs on your night. In a few seconds, you note six habits.")}</p>
                <dl className="st-chap__data">
                    <div><dt>{t("Last caffeine")}</dt><dd>{Value(14, 30)}</dd></div>
                    <div><dt>{t("Screens before bed")}</dt><dd>{t("{0} min", 45)}</dd></div>
                    <div><dt>{t("Stress")}</dt><dd>4/10</dd></div>
                </dl>
                <p className="st-chap__note">{t("Habit score {0}/100, for information only", 68)} <span className="st-sample">{t("Example")}</span></p>
            </article>

            <article className="st-chap" data-st-chap>
                <h2 className="st-chap__title"><time dateTime={Iso(23, 10)}>{Clock(23, 10)}</time> {t("Bedtime")}</h2>
                <p className="st-chap__text">{t("You note the time you went to bed and how long it took you to fall asleep. An honest estimate is enough.")}</p>
                <dl className="st-chap__data">
                    <div><dt>{t("Bedtime")}</dt><dd>{Value(23, 10)}</dd></div>
                    <div><dt>{t("Time to fall asleep")}</dt><dd>{t("{0} min", latency)}</dd></div>
                </dl>
            </article>

            <article className="st-chap" data-st-chap>
                <h2 className="st-chap__title"><time dateTime={Iso(3, 12)}>{Clock(3, 12)}</time> {t("Awakenings")}</h2>
                <p className="st-chap__text">{t("Each awakening counts for {0} minutes. It often explains a long but tiring night.", data.minutesPerAwakening)}</p>
                <dl className="st-chap__data">
                    <div><dt>{t("Awakenings")}</dt><dd>{awakenings} × {t("{0} min", data.minutesPerAwakening)}</dd></div>
                </dl>
            </article>

            <article className="st-chap" data-st-chap>
                <h2 className="st-chap__title"><time dateTime={Iso(6, 55)}>{Clock(6, 55)}</time> {t("Wake-up time")}</h2>
                <p className="st-chap__text">{t("One minute to say how you slept, and how you feel.")}</p>
                <dl className="st-chap__data">
                    <div><dt>{t("Wake-up time")}</dt><dd>{Value(6, 55)}</dd></div>
                    <div><dt>{t("Sleep quality")}</dt><dd>7/10</dd></div>
                    <div><dt>{t("Feeling on waking")}</dt><dd>6/10</dd></div>
                </dl>
            </article>

            <article className="st-chap st-chap--score" data-st-chap>
                <h2 className="st-chap__title"><time dateTime={Iso(7, 0)}>{Clock(7, 0)}</time> {t("Your score")}</h2>
                <p className="st-score"><span data-st-count="74">74</span><small>/{data.maxTotalScore}</small> <span className="st-sample">{t("Example")}</span></p>
                <dl className="st-score__parts">
                    <div><dt>{t("Duration")}</dt><dd>31/{data.maxDurationPoints}</dd></div>
                    <div><dt>{t("Quality")}</dt><dd>24/{data.maxQualityPoints}</dd></div>
                    <div><dt>{t("Routine")}</dt><dd>19/{data.maxRoutinePoints}</dd></div>
                </dl>
                <p className="st-chap__text">
                    {t("Actual duration: {0} in bed − {1} − {2} × {3} =", t("{0} h {1:00}", 7, "45"),
                        t("{0} min", latency), awakenings, t("{0} min", data.minutesPerAwakening))}{' '}
                    <strong>{t("{0} h {1:00}", data.exampleHours, String(data.exampleMinutes).padStart(2,"0"))}</strong>.{' '}
                    {t("Your dashboard shows the new score right away, without reloading the page.")}
                </p>
            </article>
        </div>
    </section>

    
    <section className="st-csec" aria-labelledby="st-weeks-title">
        <div className="container-xxl">
            <div className="st-weeks">
                <div className="st-weeks__copy">
                    <h2 className="st-csec__title" id="st-weeks-title">{t("Over the weeks, regularity shows.")}</h2>
                    <p className="st-csec__lead">
                        {t("Over 7, 30 or 90 days, your trends show what is moving. Regularity counts for {0} points: it measures how much your bedtimes and wake-up times vary over {1} days.",
                            data.maxRoutinePoints, data.routineWindowDays)}
                    </p>
                </div>
                <figure className="st-diary">
                    <svg className="st-diary__svg" viewBox="0 0 640 300" role="img" aria-label={diaryLabel} data-st-diary>
                        <g className="st-diary__grid" data-st-diary-grid></g>
                        <g className="st-diary__rows" data-st-diary-rows></g>
                    </svg>
                    <figcaption className="st-diary__cap"><span className="st-sample">{t("Sample data")}</span> {t("Each line is a night, from bedtime to wake-up.")}</figcaption>
                    <details className="st-diary__data">
                        <summary>{t("Show the data")}</summary>
                        <div className="table-responsive">
                            <table className="table table-sm">
                                <thead>
                                <tr>
                                    <th scope="col">{t("Night")}</th>
                                    <th scope="col">{t("Bedtime")}</th>
                                    <th scope="col">{t("Wake-up time")}</th>
                                </tr>
                                </thead>
                                <tbody>
                                {nights.map(([h,m,wh,wm],i) => <tr key={i}><th scope="row">{t('N-{0}',nights.length-i)}</th><td>{Value(h,m)}</td><td>{Value(wh,wm)}</td></tr>)}
</tbody>
                            </table>
                        </div>
                    </details>
                </figure>
            </div>
        </div>
    </section>

    
    <section className="st-csec st-csec--band" id="tarifs" aria-labelledby="st-plans-title">
        <div className="container-xxl">
            <h2 className="st-csec__title st-csec__title--center" id="st-plans-title">{t("Tracking is free. Reports are paid with credits.")}</h2>
            <div className="st-plans">
                <div className="st-plans__col">
                    <h3 className="st-plans__name">{t("Free")}</h3>
                    <p className="st-plans__price">{Price(0)}</p>
                    <ul className="st-plans__list">
                        <li>{t("Sleep and habit tracking")}</li>
                        <li>{t("Score and dashboard over 7, 30 or 90 days")}</li>
                        <li>{t("Articles and equipment")}</li>
                        <li><strong>{t("{0} credits offered at sign-up", data.freeCredits)}</strong></li>
                    </ul>
                </div>
                <div className="st-plans__col">
                    {data.package ? (<>
                        <h3 className="st-plans__name">{t("{0} credits", data.package.credits)}</h3>
                        <p className="st-plans__price">{Price(data.package.priceUsd)}</p>
                    </>) : (<>
                        <h3 className="st-plans__name">{t("Premium reports")}</h3>
                    </>)}
                    <ul className="st-plans__list">
                        <li>{t("1 credit = 1 report over the period of your choice")}</li>
                        <li>{t("Score breakdown, trends, recommendations")}</li>
                        <li>{t("As a PDF or by email, with a summary written by AI")}</li>
                        <li>{t("Secure payment with Stripe")}</li>
                    </ul>
                </div>
            </div>
            <div className="text-center">
                {!publicMode ? (<>
                    <a className="btn btn-st btn-lg" href={appRoutes.credits}>{t("See my credits")}</a>
                </>) : (<>
                    <a className="btn btn-st btn-lg" href={signUp}>{t("Create my account")}</a>
                </>)}
            </div>
        </div>
    </section>

    
    <nav className="st-csec st-csec--tight" aria-label={t("To go further")}>
        <div className="container-xxl">
            <ul className="st-more list-unstyled">
                <li><a className="st-more__link" href={appRoutes.articles}><span className="st-more__name">{t("Articles")}</span><span className="st-more__text">{t("Understanding sleep, without jargon.")}</span></a></li>
                <li><a className="st-more__link" href={appRoutes.equipment}><span className="st-more__name">{t("Equipment")}</span><span className="st-more__text">{t("A selection for the bedroom, with affiliate links clearly marked.")}</span></a></li>
            </ul>
        </div>
    </nav>

    
    <section className="st-dawn" aria-labelledby="st-dawn-title">
        <div className="container-xxl st-dawn__inner">
            {!publicMode ? (<>
                <h2 className="st-dawn__title" id="st-dawn-title">{t("Tonight, note your habits. Tomorrow morning, your score will be waiting.")}</h2>
                <div className="st-dawn__actions">
                    <a className="btn btn-st btn-lg" href={appRoutes.tracking}>{t("Record my night")}</a>
                </div>
            </>) : (<>
                <h2 className="st-dawn__title" id="st-dawn-title">{t("Try it tonight. Tomorrow morning, you will have your score.")}</h2>
                <div className="st-dawn__actions">
                    <a className="btn btn-st btn-lg" href={signUp}>{t("Start for free")}</a>
                    <a className="btn btn-st-ghost btn-lg" href={logIn}>{t("I already have an account")}</a>
                </div>
            </>)}
        </div>
    </section>

    <p className="container-xxl st-disclaimer">
        {t("SleepTrack provides tracking and information, never a medical diagnosis.")}{' '}
        {t("If you have a sleep disorder, consult a health professional.")}
    </p>
</div>


</div>)
}
