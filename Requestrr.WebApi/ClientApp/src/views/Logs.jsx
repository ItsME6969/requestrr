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
  const loadMoreRef = useRef(null);

  const query = useMemo(() => {
    const params = new URLSearchParams({ skip: "0", take: String(pageSize) });
    if (level) params.set("level", level);
    if (category) params.set("category", category);
    if (search) params.set("search", search);
    return params.toString();
  }, [level, category, search]);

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
        setTotal(data.total || 0);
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
  }, [token, level, category, search]);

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
                    <small className={connected ? "text-success" : "text-muted"}>{connected ? "Live updates connected" : "Live updates disconnected"}</small>
                  </div>
                  <Button color="danger" size="sm" onClick={() => setConfirmOpen(true)} disabled={deleting || !total}>
                    {deleting ? "Deleting..." : "Delete all logs"}
                  </Button>
                </div>
                <Row className="mt-3 records-filters" style={{ marginLeft: 0, marginRight: 0 }}>
                  <Col md="3" className="mb-2" style={{ minWidth: 0 }}><Input type="select" value={level} onChange={event => setLevel(event.target.value)}>{levels.map(item => <option key={item} value={item}>{item || "All levels"}</option>)}</Input></Col>
                  <Col md="4" className="mb-2" style={{ minWidth: 0 }}><Input placeholder="Filter category" value={category} onChange={event => setCategory(event.target.value)} /></Col>
                  <Col md="5" className="mb-2" style={{ minWidth: 0 }}><Input placeholder="Search message or exception" value={search} onChange={event => setSearch(event.target.value)} /></Col>
                </Row>
              </CardHeader>
              <CardBody className="records-body">
                {error ? <p className="text-danger">{error}</p> : null}
                <div className="records-mobile">
                  {entries.map(entry => <article className="record-card log-card" key={entry.id}>
                    <div className="log-card-heading"><strong className={levelClass(entry.level)}>{entry.level}</strong><time>{new Date(entry.timestamp).toLocaleString()}</time></div>
                    <div className="log-card-message">{entry.message}</div>
                    <div className="log-card-category">{entry.category}</div>
                    {entry.exception ? <details className="mt-2"><summary>Exception details</summary><pre>{entry.exception}</pre></details> : null}
                  </article>)}
                  {!entries.length && !loading && !error ? <p className="records-empty">No logs recorded.</p> : null}
                </div>
                <div className="records-desktop" style={{ width: "100%", overflowX: "hidden" }}>
                  <Table className="align-items-center table-flush" style={{ tableLayout: "fixed", width: "100%", maxWidth: "100%" }}>
                    <thead className="thead-light"><tr><th style={{ width: "150px", whiteSpace: "normal" }}>Time</th><th style={{ width: "125px", minWidth: "125px", whiteSpace: "nowrap" }}>Level</th><th style={{ width: "22%", whiteSpace: "normal" }}>Category</th><th style={{ whiteSpace: "normal" }}>Message</th></tr></thead>
                    <tbody>
                      {entries.map(entry => <tr key={entry.id}>
                        <td className="text-nowrap" style={{ maxWidth: "150px" }}>{new Date(entry.timestamp).toLocaleString()}</td>
                        <td className={levelClass(entry.level)} style={{ width: "125px", minWidth: "125px", overflow: "visible", whiteSpace: "nowrap", wordBreak: "normal" }}>{entry.level}</td>
                        <td style={{ minWidth: 0, overflow: "hidden", overflowWrap: "anywhere", wordBreak: "break-all", whiteSpace: "normal" }}>{entry.category}</td>
                        <td style={{ minWidth: 0, overflow: "hidden", overflowWrap: "anywhere", wordBreak: "break-all", whiteSpace: "normal" }}>
                          <div style={{ maxWidth: "100%", overflowWrap: "anywhere", wordBreak: "break-all", whiteSpace: "normal" }}>{entry.message}</div>
                          {entry.exception ? <details className="mt-2"><summary className="text-muted">Exception details</summary><pre className="small mt-2" style={{ whiteSpace: "pre-wrap", overflowWrap: "anywhere", wordBreak: "break-all", maxWidth: "100%" }}>{entry.exception}</pre></details> : null}
                        </td>
                      </tr>)}
                      {!entries.length && !loading && !error ? <tr><td colSpan="4" className="text-center">No logs recorded.</td></tr> : null}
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

export default Logs;
