import { useEffect, useRef, useState } from "react";
import { useSelector } from "react-redux";
import {
  Card,
  CardBody,
  CardHeader,
  Container,
  Table,
  Row,
  Col,
  Button,
  Modal,
  ModalHeader,
  ModalBody,
  ModalFooter
} from "reactstrap";
import UserHeader from "../components/Headers/UserHeader.jsx";
import "./MobileRecords.css";

function History() {
  const [entries, setEntries] = useState([]);
  const [error, setError] = useState("");
  const [deleting, setDeleting] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [hasMore, setHasMore] = useState(false);
  const [cursor, setCursor] = useState(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const loadMoreRef = useRef(null);
  const token = useSelector(state => state.user.token);
  const pageSize = 25;
  const getTmdbUrl = entry => {
    if (!entry.mediaId || (entry.mediaType !== "Movie" && entry.mediaType !== "TV Show")) {
      return null;
    }

    const mediaType = entry.mediaType === "Movie" ? "movie" : "tv";
    return `https://www.themoviedb.org/${mediaType}/${entry.mediaId}`;
  };

  const getDiscordUrl = entry => entry.userId ? `https://discord.com/users/${entry.userId}` : null;

  useEffect(() => {
    setEntries([]);
    setHasMore(false);
    setCursor(null);
    setLoadingMore(true);
    fetch(`../api/history?skip=0&take=${pageSize}`, {
      headers: {
        Accept: "application/json",
        Authorization: `Bearer ${token}`
      }
    })
      .then(response => response.ok ? response.json() : Promise.reject())
      .then(data => {
        setEntries(data.entries || []);
        setHasMore(Boolean(data.hasMore));
        setCursor(data.nextCursor || null);
      })
      .catch(() => setError("Unable to load request history."))
      .finally(() => setLoadingMore(false));
  }, [token]);

  useEffect(() => {
    if (!loadMoreRef.current || !hasMore || loadingMore) {
      return undefined;
    }

    const observer = new IntersectionObserver(([entry]) => {
      if (entry.isIntersecting) {
        setLoadingMore(true);
        const cursorQuery = cursor
          ? `beforeTicks=${cursor.beforeTicks}&beforeId=${cursor.beforeId}`
          : `skip=${entries.length}`;
        fetch(`../api/history?${cursorQuery}&take=${pageSize}`, {
          headers: {
            Accept: "application/json",
            Authorization: `Bearer ${token}`
          }
        })
          .then(response => response.ok ? response.json() : Promise.reject())
          .then(data => {
            setEntries(current => [...current, ...(data.entries || [])]);
            setHasMore(Boolean(data.hasMore));
            setCursor(data.nextCursor || null);
          })
          .catch(() => setError("Unable to load more request history."))
          .finally(() => setLoadingMore(false));
      }
    }, { rootMargin: "200px" });

    observer.observe(loadMoreRef.current);
    return () => observer.disconnect();
  }, [entries.length, cursor, hasMore, loadingMore, token]);

  const deleteHistory = () => {
    setConfirmOpen(true);
  };

  const confirmDeleteHistory = () => {
    setDeleting(true);
    setError("");
    fetch("../api/history", {
      method: "DELETE",
      headers: {
        Authorization: `Bearer ${token}`
      }
    })
      .then(response => response.ok ? setEntries([]) : Promise.reject())
      .then(() => setHasMore(false))
      .then(() => setConfirmOpen(false))
      .catch(() => setError("Unable to delete request history."))
      .finally(() => setDeleting(false));
  };

  return (
    <>
      <UserHeader title="Request history" description="All media requests, requesters, and destination applications." />
      <Container className="mt--7" fluid>
        <Row>
          <Col>
            <Card className="bg-secondary shadow">
              <CardHeader className="bg-white border-0">
                <div className="d-flex justify-content-between align-items-center">
                  <h3 className="mb-0">Requests</h3>
                  <Button color="danger" size="sm" onClick={deleteHistory} disabled={deleting || !entries.length}>
                    {deleting ? "Deleting..." : "Delete all history"}
                  </Button>
                </div>
              </CardHeader>
              <CardBody className="records-body">
                {error ? <p className="text-danger">{error}</p> : null}
                <div className="records-mobile">
                  {entries.map((entry, index) => (
                    <article className="record-card" key={`${entry.requestedAt}-${entry.mediaId}-${index}`}>
                      <div className="record-title">{getTmdbUrl(entry) ? <a href={getTmdbUrl(entry)} target="_blank" rel="noreferrer">{entry.mediaTitle}</a> : entry.mediaTitle}</div>
                      <div className="record-meta">{entry.mediaType}{entry.season ? ` · ${entry.season}` : ""}</div>
                      <div className="record-row"><span>Requested</span><span>{new Date(entry.requestedAt).toLocaleString()}</span></div>
                      <div className="record-row"><span>User</span><span>{entry.avatarUrl ? <img src={entry.avatarUrl} alt="" className="avatar avatar-sm rounded-circle mr-2" /> : null}{getDiscordUrl(entry) ? <a href={getDiscordUrl(entry)} target="_blank" rel="noreferrer">{entry.username}</a> : entry.username}</span></div>
                      <div className="record-row"><span>Application</span><span>{entry.applicationUrl ? <a href={entry.applicationUrl} target="_blank" rel="noreferrer">{entry.application}</a> : entry.application}</span></div>
                    </article>
                  ))}
                  {!entries.length && !error && !loadingMore ? <p className="records-empty">No requests recorded yet.</p> : null}
                </div>
                <div className="table-responsive records-desktop">
                  <Table className="align-items-center table-flush" responsive>
                    <thead className="thead-light">
                      <tr>
                        <th>Requested</th>
                        <th>Media</th>
                        <th>Type</th>
                        <th>Season</th>
                        <th>User</th>
                        <th>Application</th>
                      </tr>
                    </thead>
                    <tbody>
                      {entries.map((entry, index) => (
                        <tr key={`${entry.requestedAt}-${entry.mediaId}-${index}`}>
                          <td>{new Date(entry.requestedAt).toLocaleString()}</td>
                          <td>
                            {getTmdbUrl(entry) ?
                              <a href={getTmdbUrl(entry)} target="_blank" rel="noreferrer">{entry.mediaTitle}</a> :
                              entry.mediaTitle}
                          </td>
                          <td>{entry.mediaType}</td>
                          <td>{entry.season || "—"}</td>
                          <td>
                            {entry.avatarUrl ? <img src={entry.avatarUrl} alt="" className="avatar avatar-sm rounded-circle mr-2" /> : null}
                            {getDiscordUrl(entry) ?
                              <a href={getDiscordUrl(entry)} target="_blank" rel="noreferrer">{entry.username}</a> :
                              entry.username}
                          </td>
                          <td>
                            {entry.applicationUrl ?
                              <a href={entry.applicationUrl} target="_blank" rel="noreferrer">{entry.application}</a> :
                              entry.application}
                          </td>
                        </tr>
                      ))}
                      {!entries.length && !error ? <tr><td colSpan="6" className="text-center">No requests recorded yet.</td></tr> : null}
                    </tbody>
                  </Table>
                </div>
                {hasMore ?
                  <div ref={loadMoreRef} className="text-center text-muted mt-4">
                    {loadingMore ? "Loading more requests..." : "Scroll for more requests"}
                  </div> : null}
              </CardBody>
            </Card>
          </Col>
        </Row>
      </Container>
      <Modal isOpen={confirmOpen} toggle={() => !deleting && setConfirmOpen(false)}>
        <ModalHeader toggle={() => !deleting && setConfirmOpen(false)}>Delete request history?</ModalHeader>
        <ModalBody>
          This will permanently delete all recorded requests. This action cannot be undone.
        </ModalBody>
        <ModalFooter>
          <Button color="secondary" onClick={() => setConfirmOpen(false)} disabled={deleting}>Cancel</Button>
          <Button color="danger" onClick={confirmDeleteHistory} disabled={deleting}>
            {deleting ? "Deleting..." : "Delete all history"}
          </Button>
        </ModalFooter>
      </Modal>
    </>
  );
}

export default History;
