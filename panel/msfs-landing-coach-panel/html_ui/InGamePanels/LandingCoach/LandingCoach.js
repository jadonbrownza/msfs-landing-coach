class IngamePanelLandingCoach extends TemplateElement {
    constructor() {
        super(...arguments);
        this.socket = null;
    }

    connectedCallback() {
        super.connectedCallback();
        this.status = this.querySelector("#status");
        this.airport = this.querySelector("#airport");
        this.runway = this.querySelector("#runway");
        this.height = this.querySelector("#height");
        this.altitude = this.querySelector("#altitude");
        this.airspeed = this.querySelector("#airspeed");
        this.score = this.querySelector("#score");
        this.querySelector("#defaults").addEventListener("mousedown", () => this.send("defaults"));
        this.querySelector("#place").addEventListener("mousedown", () => this.send("place"));
        this.querySelector("#resume").addEventListener("mousedown", () => this.send("resume"));
        this.querySelector("#next").addEventListener("mousedown", () => this.send("next"));
        this.querySelector("#credit").addEventListener("mousedown", () => this.send("openSite"));
        this.connect();
    }

    send(cmd) {
        if (this.socket && this.socket.readyState === 1) {
            this.socket.send(JSON.stringify({ cmd: cmd }));
        }
    }

    connect() {
        this.socket = new WebSocket("ws://127.0.0.1:18170/");
        this.socket.onmessage = (event) => {
            const state = JSON.parse(event.data);
            this.status.textContent = state.status || "";
            this.airport.textContent = state.airport || "-";
            this.runway.textContent = state.runway || "-";
            this.height.textContent = state.height || "-";
            this.altitude.textContent = state.altitude || "-";
            this.airspeed.textContent = state.airspeed || "-";
            this.score.textContent = state.score == null ? "-" : state.score;
            this.querySelector("#place").disabled = !state.canPlace;
            this.querySelector("#resume").disabled = !state.canResume;
            this.querySelector("#next").disabled = !state.canNext;
        };
        this.socket.onclose = () => setTimeout(() => this.connect(), 2000);
    }
}

window.customElements.define("ingamepanel-landing-coach", IngamePanelLandingCoach);
if (typeof checkAutoload === "function") checkAutoload();
