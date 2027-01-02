import { useEffect, useMemo, useRef, useState } from "react";
import { useSelector } from "react-redux";
import {
  Button,
  Card,
  CardBody,
  CardHeader,
  Col,
  Container,
  Input,
  Modal,
  ModalBody,
  ModalFooter,
  ModalHeader,
  Row,
  Table
} from "reactstrap";
import UserHeader from "../components/Headers/UserHeader.jsx";
import "./MobileRecords.css";

const pageSize = 100;
const levels = ["", "Trace", "Debug", "Information", "Warning", "Error", "Critical"];
const groupWindowMs = 5 * 60 * 1000;

const levelLabel = level => ({
  Trace: "TRACE",
  Debug: "DEBUG",
  Information: "INFO",
  Warning: "WARN",
  Error: "ERROR",
  Critical: "CRITICAL"
}[level] || (level || "UNKNOWN").toUpperCase());

const displayMessage = entry => {
  const message = entry.message || "";
  if (!entry.exception) return message;

  // Older persisted entries may have appended the exception message to the
  // formatted message without a separator. Strip that duplicate at render
  // time so existing logs become readable without rewriting the log file.
  const firstLine = entry.exception.split("\n")[0] || "";
  const separator = firstLine.indexOf(": ");
  const exceptionMessage = separator >= 0 ? firstLine.substring(separator + 2) : "";
  if (exceptionMessage && message.endsWith(exceptionMessage)) {
    return message.substring(0, message.length - exceptionMessage.length).replace(/[\s:]+$/, "");
  }

  return message.replace(/([a-z)])(Connection refused\b)/g, "$1 $2");
};

const sourceLabel = category => {
  if (!category) return "Application";
  if (category.startsWith("System.Net.Http.HttpClient.")) return "HTTP";
  if (category.startsWith("Microsoft.Hosting.") || category.startsWith("Microsoft.AspNetCore.")) return "System";
  if (/Seerr/i.test(category)) return "Seerr";
  if (/Discord|ChatBot/i.test(category)) return "Discord";
  if (/Sonarr/i.test(category)) return "Sonarr";
  if (/Radarr/i.test(category)) return "Radarr";
  if (/Lidarr/i.test(category)) return "Lidarr";
  if (/Ombi/i.test(category)) return "Ombi";
  const leaf = category.split(".").pop() || category;
  return leaf.replace(/(Client|Service|Controller|Provider)$/i, "") || "Application";
};

const isDiagnostic = entry => {
  const category = entry.category || "";
  return (category.startsWith("System.Net.Http.") || category.startsWith("Microsoft.")) &&
    !["Warning", "Error", "Critical"].includes(entry.level);
};

const groupEntries = entries => entries.reduce((groups, entry) => {
  const previous = groups[groups.length - 1];
  const sameEvent = previous &&
    previous.source === sourceLabel(entry.category) &&
    previous.entry.level === entry.level &&
    previous.entry.message === entry.message &&
    previous.entry.exception === entry.exception &&
    Math.abs(new Date(previous.entry.timestamp).getTime() - new Date(entry.timestamp).getTime()) <= groupWindowMs;

  if (sameEvent) {
    previous.entries.push(entry);
    previous.firstTimestamp = entry.timestamp;
    return groups;
  }

  groups.push({ entry, entries: [entry], source: sourceLabel(entry.category), firstTimestamp: entry.timestamp });
  return groups;
}, []);

function Logs() {
  const token = useSelector(state => state.user.token);
  const [entries, setEntries] = useState([]);
  const [level, setLevel] = useState("");
  const [category, setCategory] = useState("");
  const [search, setSearch] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [hasMore, setHasMore] = useState(false);
  const [total, setTotal] = useState(0);
  const [deleting, setDeleting] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [connected, setConnected] = useState(false);
  const [showDiagnostics, setShowDiagnostics] = useState(false);
  const loadMoreRef = useRef(null);

  const visibleEntries = useMemo(
    () => showDiagnostics ? entries : entries.filter(entry => !isDiagnostic(entry)),
    [entries, showDiagnostics]
  );
  const groupedEntries = useMemo(() => groupEntries(visibleEntries), [visibleEntries]);
  const errorCount = visibleEntries.filter(entry => ["Error", "Critical"].includes(entry.level)).length;
  const warningCount = visibleEntries.filter(entry => entry.level === "Warning").length;
  const hiddenDiagnosticCount = entries.length - visibleEntries.length;

  const query = useMemo(() => {
    const params = new URLSearchParams({ skip: "0", take: String(pageSize) });
    if (level) params.set("level", level);
    if (category) params.set("category", category);
    if (search) params.set("search", search);
    if (showDiagnostics) params.set("includeDiagnostics", "true");
    return params.toString();
  }, [level, category, search, showDiagnostics]);

  const loadLogs = (append = false) => {
    const skip = append ? entries.length : 0;
    const params = new URLSearchParams(query);
    params.set("skip", String(skip));
    setError("");
    append ? setLoadingMore(true) : setLoading(true);
    fetch(`../api/logs?${params.toString()}`, {
      headers: { Accept: "application/json", Authorization: `Bearer ${token}` }
    })
      .then(response => response.ok ? response.json() : Promise.reject())
      .then(data => {
        setEntries(current => append ? [...current, ...(data.entries || [])] : (data.entries || []));
        setHasMore(Boolean(data.hasMore));
        setTotal(data.total || (data.entries || []).length);
      })
      .catch(() => setError("Unable to load logs."))
      .finally(() => append ? setLoadingMore(false) : setLoading(false));
  };

  useEffect(() => {
    setEntries([]);
    setHasMore(false);
    loadLogs(false);
  }, [token, query]);

  useEffect(() => {
    if (!loadMoreRef.current || !hasMore || loadingMore) {
      return undefined;
    }

    const observer = new IntersectionObserver(([entry]) => {
      if (entry.isIntersecting && !loadingMore) {
        loadLogs(true);
      }
    }, { rootMargin: "300px" });

    observer.observe(loadMoreRef.current);
    return () => observer.disconnect();
  }, [entries.length, hasMore, loadingMore, token, query]);

  useEffect(() => {
    if (!token) return undefined;
    const protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
    const basePath = window.location.pathname.split("/admin")[0].replace(/\/$/, "");
    let socket;
    let reconnectTimer;
    let stopped = false;
    const connect = () => {
      if (stopped) return;
      socket = new WebSocket(`${protocol}//${window.location.host}${basePath}/api/logs/ws?access_token=${encodeURIComponent(token)}`);
      socket.onopen = () => setConnected(true);
      socket.onclose = () => {
        setConnected(false);
        if (!stopped) reconnectTimer = setTimeout(connect, 3000);
      };
      socket.onerror = () => setConnected(false);
      socket.onmessage = event => {
        const message = JSON.parse(event.data);
        if (message.type === "cleared") {
          setEntries([]);
          setTotal(0);
          setHasMore(false);
          return;
        }
        if (message.type !== "entry" || !message.entry) return;
        const entry = message.entry;
        if (!showDiagnostics && isDiagnostic(entry)) return;
        const matchesLevel = !level || entry.level.toLowerCase() === level.toLowerCase();
        const matchesCategory = !category || entry.category.toLowerCase().includes(category.toLowerCase());
        const text = `${entry.message || ""} ${entry.exception || ""}`.toLowerCase();
        const matchesSearch = !search || text.includes(search.toLowerCase());
        if (matchesLevel && matchesCategory && matchesSearch) {
          setTotal(current => current + 1);
          setEntries(current => [entry, ...current.filter(item => item.id !== entry.id)]);
        }
      };
    };
    connect();
    return () => {
      stopped = true;
      clearTimeout(reconnectTimer);
      if (socket) socket.close();
    };
  }, [token, level, category, search, showDiagnostics]);

  const confirmDeleteLogs = () => {
    setDeleting(true);
    setError("");
    fetch("../api/logs", {
      method: "DELETE",
      headers: { Authorization: `Bearer ${token}` }
    })
      .then(response => response.ok ? undefined : Promise.reject())
      .then(() => {
        setEntries([]);
        setTotal(0);
        setHasMore(false);
        setConfirmOpen(false);
      })
      .catch(() => setError("Unable to delete logs."))
      .finally(() => setDeleting(false));
  };

  const levelClass = entryLevel => ({
    Trace: "text-muted",
    Debug: "text-info",
    Information: "text-primary",
    Warning: "text-warning",
    Error: "text-danger",
    Critical: "text-danger font-weight-bold"
  }[entryLevel] || "");

  return (
    <>
      <UserHeader title="Application logs" description="Live, searchable logs from Requestrr and its background services." />
      <Container className="mt--7" fluid>
        <Row>
          <Col>
            <Card className="bg-secondary shadow">
              <CardHeader className="bg-white border-0">
                <div className="d-flex justify-content-between align-items-center flex-wrap">
                  <div>
                    <h3 className="mb-1">Logs</h3>
                    <div className="logs-status-row">
                      <small className={connected ? "text-success" : "text-muted"}>{connected ? "Live updates connected" : "Live updates disconnected"}</small>
                      <span className="logs-summary"><strong>{errorCount}</strong> errors · <strong>{warningCount}</strong> warnings</span>
                    </div>
                  </div>
                  <div className="logs-actions">
                    <Button color={showDiagnostics ? "info" : "secondary"} outline={!showDiagnostics} size="sm" onClick={() => setShowDiagnostics(current => !current)}>
                      {showDiagnostics ? "Hide diagnostics" : "Show diagnostics"}
                    </Button>
                    <Button color="danger" size="sm" onClick={() => setConfirmOpen(true)} disabled={deleting || !total}>
                      {deleting ? "Deleting..." : "Delete all logs"}
                    </Button>
                  </div>
                </div>
                <Row className="mt-3 records-filters" style={{ marginLeft: 0, marginRight: 0 }}>
                  <Col md="3" className="mb-2" style={{ minWidth: 0 }}><Input type="select" value={level} onChange={event => setLevel(event.target.value)}>{levels.map(item => <option key={item} value={item}>{item || "All levels"}</option>)}</Input></Col>
                  <Col md="4" className="mb-2" style={{ minWidth: 0 }}><Input placeholder="Filter category" value={category} onChange={event => setCategory(event.target.value)} /></Col>
                  <Col md="5" className="mb-2" style={{ minWidth: 0 }}><Input placeholder="Search message or exception" value={search} onChange={event => setSearch(event.target.value)} /></Col>
                </Row>
              </CardHeader>
              <CardBody className="records-body">
                {error ? <p className="text-danger">{error}</p> : null}
                {!showDiagnostics && hiddenDiagnosticCount ? <div className="logs-diagnostics-note">{hiddenDiagnosticCount} framework diagnostic{hiddenDiagnosticCount === 1 ? "" : "s"} hidden. Use “Show diagnostics” to view them.</div> : null}
                <div className="records-mobile">
                  {groupedEntries.map(group => <LogCard key={group.entry.id} group={group} levelClass={levelClass} />)}
                  {!groupedEntries.length && !loading && !error ? <p className="records-empty">No logs recorded.</p> : null}
                </div>
                <div className="records-desktop" style={{ width: "100%", overflowX: "hidden" }}>
                  <Table className="align-items-center table-flush logs-table" style={{ tableLayout: "fixed", width: "100%", maxWidth: "100%" }}>
                    <thead className="thead-light"><tr><th style={{ width: "145px" }}>Time</th><th style={{ width: "82px" }}>Level</th><th style={{ width: "125px" }}>Source</th><th>Event</th></tr></thead>
                    <tbody>
                      {groupedEntries.map(group => <LogTableRow key={group.entry.id} group={group} levelClass={levelClass} />)}
                      {!groupedEntries.length && !loading && !error ? <tr><td colSpan="4" className="text-center">No logs recorded.</td></tr> : null}
                    </tbody>
                  </Table>
                </div>
                {hasMore ? <div ref={loadMoreRef} className="text-center text-muted mt-4">{loadingMore ? "Loading more logs..." : "Scroll for more logs"}</div> : null}
              </CardBody>
            </Card>
          </Col>
        </Row>
      </Container>
      <Modal isOpen={confirmOpen} toggle={() => !deleting && setConfirmOpen(false)}>
        <ModalHeader toggle={() => !deleting && setConfirmOpen(false)}>Delete application logs?</ModalHeader>
        <ModalBody>This will permanently delete all recorded application logs. This action cannot be undone.</ModalBody>
        <ModalFooter>
          <Button color="secondary" onClick={() => setConfirmOpen(false)} disabled={deleting}>Cancel</Button>
          <Button color="danger" onClick={confirmDeleteLogs} disabled={deleting}>{deleting ? "Deleting..." : "Delete all logs"}</Button>
        </ModalFooter>
      </Modal>
    </>
  );
}

function GroupMeta({ group }) {
  return group.entries.length > 1 ? <span className="log-occurrences">{group.entries.length} occurrences · first {new Date(group.firstTimestamp).toLocaleTimeString()}</span> : null;
}

function LogDetails({ entry }) {
  const technicalDetails = [
    entry.category,
    entry.eventId ? `Event ${entry.eventId}` : "",
    displayMessage(entry)
  ].filter(Boolean).join("\n");

  return <details className="log-details">
    <summary>{entry.exception ? "Show exception details" : "Show technical details"}</summary>
    {entry.exception ? <>
      <div className="log-details-meta">{entry.category}{entry.eventId ? ` · event ${entry.eventId}` : ""}</div>
      <pre>{entry.exception}</pre>
    </> : <pre className="log-technical-details">{technicalDetails}</pre>}
  </details>;
}

function LogCard({ group, levelClass }) {
  const entry = group.entry;
  return <article className="record-card log-card">
    <div className="log-card-heading">
      <span className={`log-level ${levelClass(entry.level)}`}>{levelLabel(entry.level)}</span>
      <span className="log-source">{group.source}</span>
      <time>{new Date(entry.timestamp).toLocaleString()}</time>
    </div>
    <div className="log-card-message">{displayMessage(entry)}</div>
    <GroupMeta group={group} />
    <LogDetails entry={entry} />
  </article>;
}

function LogTableRow({ group, levelClass }) {
  const entry = group.entry;
  return <tr>
    <td className="text-nowrap log-time">{new Date(entry.timestamp).toLocaleString()}</td>
    <td><span className={`log-level ${levelClass(entry.level)}`}>{levelLabel(entry.level)}</span></td>
    <td><span className="log-source">{group.source}</span></td>
    <td className="log-event-cell">
      <div className="log-event-message">{displayMessage(entry)}</div>
      <GroupMeta group={group} />
      <LogDetails entry={entry} />
    </td>
  </tr>;
}

export default Logs;
