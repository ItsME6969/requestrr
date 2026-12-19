/*!

=========================================================
* Argon Dashboard React - v1.0.0
=========================================================

* Product Page: https://www.creative-tim.com/product/argon-dashboard-react
* Copyright 2019 Creative Tim (https://www.creative-tim.com)
* Licensed under MIT (https://github.com/creativetimofficial/argon-dashboard-react/blob/master/LICENSE.md)

* Coded by Creative Tim

=========================================================

* The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

*/
import { useEffect, useState } from "react";
import { Oval } from 'react-loader-spinner'
import { useDispatch, useSelector } from 'react-redux';
import { Alert } from "reactstrap";
import { testSettings } from "../store/actions/ChatClientsActions"
import { getSettings } from "../store/actions/ChatClientsActions"
import { getDiscordSetup } from "../store/actions/ChatClientsActions"
import { save } from "../store/actions/ChatClientsActions"
import MultiDropdown from "../components/Inputs/MultiDropdown"
import Dropdown from "../components/Inputs/Dropdown"
import "./ChatClients.css";

// reactstrap components
import {
  Button,
  Card,
  CardHeader,
  CardBody,
  FormGroup,
  Form,
  Input,
  Container,
  Row,
  Col,
  Modal,
  ModalHeader,
  ModalBody,
  ModalFooter
} from "reactstrap";
// core components
import UserHeader from "../components/Headers/UserHeader.jsx";


function ChatClients(props) {
  const [isLoading, setIsLoading] = useState(true);
  const [isSaving, setIsSaving] = useState(false);
  const [saveAttempted, setSaveAttempted] = useState(false);
  const [saveSuccess, setSaveSuccess] = useState(false);
  const [saveError, setSaveError] = useState("");
  const [isCopyingLink, setIsCopyingLink] = useState(false);
  const [isTestingSettings, setIsTestingSettings] = useState(false);
  const [testSettingsRequested, setTestSettingsRequested] = useState(false);
  const [testSettingsSuccess, setTestSettingsSuccess] = useState(false);
  const [testSettingsError, setTestSettingsError] = useState("");
  const [monitoredChannels, setMonitoredChannels] = useState([]);
  const [statusMessage, setStatusMessage] = useState("");
  const [enableRequestsThroughDirectMessages, setEnableRequestsThroughDirectMessages] = useState(true);
  const [chatClient, setChatClient] = useState("");
  const [chatClientChanged, setChatClientChanged] = useState(false);
  const [chatClientInvalid, setChatClientInvalid] = useState(false);
  const [clientId, setClientId] = useState("");
  const [clientIdChanged, setClientIdChanged] = useState(false);
  const [clientIdInvalid, setClientIdInvalid] = useState(false);
  const [botToken, setBotToken] = useState("");
  const [botTokenConfigured, setBotTokenConfigured] = useState(false);
  const [botTokenChanged, setBotTokenChanged] = useState(false);
  const [botTokenInvalid, setBotTokenInvalid] = useState(false);
  const [tvShowRoles, setTvShowRoles] = useState([]);
  const [movieRoles, setMovieRoles] = useState([]);
  const [musicRoles, setMusicRoles] = useState([]);
  const [automaticallyNotifyRequesters, setAutomaticallyNotifyRequesters] = useState(true);
  const [notificationMode, setNotificationMode] = useState("PrivateMessages");
  const [notificationChannels, setNotificationChannels] = useState([]);
  const [automaticallyPurgeCommandMessages, setAutomaticallyPurgeCommandMessages] = useState(true);
  const [language, setLanguage] = useState("english");
  const [availableLanguages, setAvailableLanguages] = useState([]);
  const [gatewayHealth, setGatewayHealth] = useState(null);
  const [discordSetup, setDiscordSetup] = useState(null);
  const [discordSetupError, setDiscordSetupError] = useState("");
  const [discordSetupExpanded, setDiscordSetupExpanded] = useState(false);
  const [guidedSetupOpen, setGuidedSetupOpen] = useState(false);
  const [guidedSetupStep, setGuidedSetupStep] = useState(1);
  const token = useSelector(state => state.user.token);

  const dispatch = useDispatch();

  useEffect(() => {
    let active = true;
    const refresh = () => fetch("../api/chatclients/discord/health", {
      headers: { Authorization: `Bearer ${token}` }, cache: "no-store"
    }).then(response => {
      if (!response.ok) throw new Error("Health unavailable");
      return response.json();
    }).then(data => { if (active) setGatewayHealth(data); })
      .catch(() => { if (active) setGatewayHealth(null); });
    refresh();
    const timer = setInterval(refresh, 15000);
    return () => { active = false; clearInterval(timer); };
  }, [token]);


  useEffect(() => {
    dispatch(getSettings(props.token))
      .then(data => {
        setIsLoading(false);
        setChatClient(data.payload.client);
        setClientId(data.payload.clientId);
        setBotToken(data.payload.botToken || "");
        setBotTokenConfigured(data.payload.botTokenConfigured === true);
        setStatusMessage(data.payload.statusMessage);
        setMonitoredChannels(data.payload.monitoredChannels);
        setEnableRequestsThroughDirectMessages(data.payload.enableRequestsThroughDirectMessages);
        setTvShowRoles(data.payload.tvShowRoles);
        setMovieRoles(data.payload.movieRoles);
        setMusicRoles(data.payload.musicRoles);
        setAutomaticallyNotifyRequesters(data.payload.automaticallyNotifyRequesters);
        setNotificationMode(data.payload.notificationMode);
        setNotificationChannels(data.payload.notificationChannels);
        setAutomaticallyPurgeCommandMessages(data.payload.automaticallyPurgeCommandMessages);
        setLanguage(data.payload.language);
        setAvailableLanguages(data.payload.availableLanguages);
      });
  }, []);


  useEffect(() => {
    let active = true;
    const refreshSetup = () => dispatch(getDiscordSetup())
      .then(data => {
        if (!active) return;
        setDiscordSetup(data);
        setDiscordSetupError("");
      })
      .catch(() => {
        if (active) setDiscordSetupError("Discord setup status is unavailable.");
      });

    refreshSetup();
    const timer = setInterval(refreshSetup, 10000);
    return () => {
      active = false;
      clearInterval(timer);
    };
  }, [dispatch]);


  useEffect(() => {
    if (chatClientChanged)
      triggerChatClientValidation();
  }, [chatClientChanged]);


  useEffect(() => {
    if (clientIdChanged)
      triggerClientIdValidation()
  }, [clientIdChanged]);


  useEffect(() => {
    if (botTokenChanged)
      triggerBotTokenValidation()
  }, [botTokenChanged]);




  const validateChatClient = () => {
    return /\S/.test(chatClient);
  };

  const validateClientId = () => {
    return /\S/.test(clientId);
  };

  const validateBotToken = () => {
    return botTokenConfigured || /\S/.test(botToken);
  };



  // const onChatClientChange = (event) => {
  //   setChatClient(event.target.value);
  //   setChatClientChanged(true);
  // };

  const triggerChatClientValidation = () => {
    setChatClientInvalid(!validateChatClient());
  };

  const onStatusMessageChange = (event) => {
    setStatusMessage(event.target.value);
  };

  const onClientIdChange = (event) => {
    setClientId(event.target.value);
    setClientIdChanged(true);
  };


  const triggerClientIdValidation = () => {
    setClientIdInvalid(!validateClientId());
  };


  const onBotTokenChange = (event) => {
    setBotToken(event.target.value);
    setBotTokenChanged(true);
    setBotTokenConfigured(false);
  };

  const onBotTokenFocus = () => {
    if (botTokenConfigured && !botToken)
      setBotToken("");
  };

  const triggerBotTokenValidation = () => {
    setBotTokenInvalid(!validateBotToken());
  };



  const buildSaveModel = () => ({
    client: chatClient,
    clientId: clientId,
    botToken: botToken,
    statusMessage: statusMessage,
    monitoredChannels: monitoredChannels,
    tvShowRoles: tvShowRoles,
    movieRoles: movieRoles,
    musicRoles: musicRoles,
    enableRequestsThroughDirectMessages: enableRequestsThroughDirectMessages,
    automaticallyNotifyRequesters: automaticallyNotifyRequesters,
    notificationMode: notificationMode,
    notificationChannels: notificationChannels,
    automaticallyPurgeCommandMessages: automaticallyPurgeCommandMessages,
    language: language,
  });

  const saveCurrentSettings = async () => {
    triggerChatClientValidation();
    triggerClientIdValidation();
    triggerBotTokenValidation();

    if (isSaving) return false;

    if (!validateChatClient() || !validateBotToken() || !validateClientId()) {
      setSaveAttempted(true);
      setSaveError("Some fields are invalid, please fix them before saving.");
      setSaveSuccess(false);
      return false;
    }

    setIsSaving(true);
    const data = await dispatch(save(buildSaveModel()));
    setIsSaving(false);

    if (data.ok) {
      setBotToken("");
      setBotTokenConfigured(true);
      setSaveAttempted(true);
      setSaveError("");
      setSaveSuccess(true);
      return true;
    }

    const error = typeof data.error === "string" ? data.error : "An unknown error occurred while saving.";
    setSaveAttempted(true);
    setSaveError(error);
    setSaveSuccess(false);
    return false;
  };

  const onSaving = (e) => {
    e.preventDefault();
    saveCurrentSettings();
  };

  const testDiscordToken = async () => {
    triggerBotTokenValidation();

    if (isTestingSettings || !validateBotToken())
      return { ok: false, error: "A bot token is required." };

    setIsTestingSettings(true);
    try {
      const data = await dispatch(testSettings({
        chatClient: chatClient,
        clientId: clientId,
        botToken: botToken,
      }));

      if (data.ok) {
        if (!clientId && data.botUserId) {
          setClientId(data.botUserId);
          setClientIdChanged(true);
        }
        setDiscordSetup({
          ...discordSetup,
          bot: data.botUserId ? {
            id: data.botUserId,
            username: data.botUsername,
            avatarUrl: data.avatarUrl
          } : discordSetup?.bot
        });
        setTestSettingsRequested(true);
        setTestSettingsError("");
        setTestSettingsSuccess(true);
      } else {
        const error = typeof data.error === "string" ? data.error : "An unknown error occurred while testing the settings";
        setTestSettingsRequested(true);
        setTestSettingsError(error);
        setTestSettingsSuccess(false);
      }

      return data;
    } catch {
      const message = "Unable to test the Discord bot right now.";
      setTestSettingsRequested(true);
      setTestSettingsError(message);
      setTestSettingsSuccess(false);
      return { ok: false, error: message };
    } finally {
      setIsTestingSettings(false);
    }
  };

  const onTestSettings = (e) => {
    e.preventDefault();
    testDiscordToken();
  };

  const getInviteUrl = () => clientId
    ? "https://discord.com/oauth2/authorize?client_id=" + encodeURIComponent(clientId) + "&permissions=522304&scope=bot%20applications.commands"
    : discordSetup?.inviteUrl || "";

  const onOpenInvite = (e) => {
    e.preventDefault();

    triggerClientIdValidation();

    const inviteUrl = getInviteUrl();
    if (inviteUrl && validateClientId())
      window.open(inviteUrl, "_blank", "noopener,noreferrer");
  };

  const onCopyInviteLink = async (e) => {
    e.preventDefault();

    const inviteUrl = getInviteUrl();
    if (!inviteUrl || !validateClientId()) return;

    await navigator.clipboard.writeText(inviteUrl);
    setIsCopyingLink(true);
    setTimeout(() => setIsCopyingLink(false), 3000);
  };

  const setupGuilds = discordSetup?.guilds || [];
  const discoveredChannelOptions = setupGuilds.flatMap(guild => (guild.channels || [])
    .filter(channel => channel.canView)
    .map(channel => ({
      id: channel.id,
      name: `${guild.name} / #${channel.name}`
    })));
  const discoveredRoleOptions = setupGuilds.flatMap(guild => (guild.roles || [])
    .map(role => ({
      id: role.id,
      name: `${guild.name} / ${role.name}`
    })));
  const addSavedOptions = (options, values) => [
    ...options,
    ...(values || [])
      .filter(value => !options.some(option => option.id === value))
      .map(value => ({ id: value, name: `ID ${value}` }))
  ];
  const channelOptions = addSavedOptions(discoveredChannelOptions, [...monitoredChannels, ...notificationChannels]);
  const roleOptions = addSavedOptions(discoveredRoleOptions, [...tvShowRoles, ...movieRoles, ...musicRoles]);
  const getSelectedOptions = (values, options) => (values || []).map(value => options.find(option => option.id === value) || { id: value, name: `ID ${value}` });
  const inviteUrl = getInviteUrl();
  const setupChecks = discordSetup?.checks || {};
  const setupStateLabel = discordSetup?.state === "connected"
    ? "Connected"
    : discordSetup?.state === "recovering"
      ? "Reconnecting"
      : discordSetup?.state === "connecting"
        ? "Connecting"
        : "Not connected";
  const setupStateDotClass = discordSetup?.state === "connected"
    ? "is-connected"
    : discordSetup?.state === "disconnected"
      ? "is-disconnected"
      : "";
  const displayedBotToken = botToken || (botTokenConfigured ? "••••••••••••••••" : "");
  const discordSetupConnected = discordSetup?.state === "connected";
  const showDiscordSetupDetails = !discordSetupConnected || discordSetupExpanded;

  const onRefreshDiscordSetup = () => {
    dispatch(getDiscordSetup())
      .then(data => {
        setDiscordSetup(data);
        setDiscordSetupError("");
      })
      .catch(() => setDiscordSetupError("Discord setup status is unavailable."));
  };

  const openGuidedSetup = () => {
    setGuidedSetupStep(1);
    setGuidedSetupOpen(true);
  };

  const openDiscordDeveloperPortal = () => {
    window.open("https://discord.com/developers/applications", "_blank", "noopener,noreferrer");
  };

  const openDiscordBotSettings = () => {
    if (clientId)
      window.open(`https://discord.com/developers/applications/${encodeURIComponent(clientId)}/bot`, "_blank", "noopener,noreferrer");
  };

  const handleGuidedTest = async () => {
    const result = await testDiscordToken();
    if (result.ok)
      setGuidedSetupStep(3);
  };

  const handleGuidedSave = async () => {
    const saved = await saveCurrentSettings();
    if (saved) {
      setGuidedSetupStep(4);
      onRefreshDiscordSetup();
    }
  };

  const handleGuidedInvite = () => {
    if (inviteUrl)
      window.open(inviteUrl, "_blank", "noopener,noreferrer");
  };

  const guidedStepTitle = [
    "Create the Discord application",
    "Create the bot and copy its token",
    "Save the bot details",
    "Invite the bot to your server",
    "Verify the connection"
  ][guidedSetupStep - 1];





  return (
    <>
      <UserHeader title="Chat Client" description="This page is for configuring your bot to your favorite chatting application" />
      <Container className="mt--7" fluid>
        <Row>
          <Col className="order-xl-1" xl="12">
            <Card className="bg-secondary shadow">
              <CardHeader className="bg-white border-0">
                <Row className="align-items-center">
                  <Col xs="12">
                    <h3 className="mb-0">Configuration</h3>
                  </Col>
                </Row>
              </CardHeader>
              <CardBody className={isLoading ? "fade" : "fade show"}>
                <div className="discord-setup-card">
                  <div className="discord-setup-heading">
                    <div>
                      <h4 className="mb-1">Discord setup</h4>
                      <p className="text-muted mb-0">Connect the bot, invite it to a server, then choose channels and roles by name.</p>
                    </div>
                    <span className={`discord-setup-state ${discordSetup?.state === "connected" ? "is-connected" : ""}`}>
                      <span className={`discord-status-dot ${setupStateDotClass}`} />{setupStateLabel}
                    </span>
                  </div>
                  {showDiscordSetupDetails ? <>
                    {discordSetup?.bot ? (
                      <p className="discord-setup-bot mb-3">
                        Connected as <strong>{discordSetup.bot.username}</strong> ({discordSetup.bot.id})
                      </p>
                    ) : null}
                    <div className="discord-setup-checks">
                      <span className={setupChecks.connected ? "is-complete" : ""}>● Gateway</span>
                      <span className={setupChecks.serverFound ? "is-complete" : ""}>● Server invited</span>
                      <span className={setupChecks.canSendMessages ? "is-complete" : ""}>● Can send messages</span>
                      <span className={setupChecks.canUseApplicationCommands ? "is-complete" : ""}>● Slash commands</span>
                    </div>
                    {setupGuilds.length > 0 ? (
                      <p className="text-muted mb-3">
                        Available servers: {setupGuilds.map(guild => guild.name).join(", ")}
                      </p>
                    ) : null}
                    {discordSetupError ? <Alert color="warning" className="mb-3">{discordSetupError}</Alert> : null}
                  </> : null}
                  <div className="discord-setup-actions">
                    <Button color="success" size="sm" onClick={openGuidedSetup}>
                      <i className="fas fa-route mr-2" />Start guided setup
                    </Button>
                    <Button color="secondary" outline size="sm" tag="a" href="https://discord.com/developers/applications" target="_blank" rel="noreferrer">
                      <i className="fas fa-cog mr-2" />Developer Portal
                    </Button>
                    <Button color="primary" size="sm" onClick={onOpenInvite} disabled={!inviteUrl || !validateClientId()}>
                      <i className="fas fa-external-link-alt mr-2" />Open Discord Invite
                    </Button>
                    <Button color="info" outline size="sm" onClick={onCopyInviteLink} disabled={!inviteUrl || !validateClientId()}>
                      <i className="fas fa-copy mr-2" />{isCopyingLink ? "Copied" : "Copy Invite Link"}
                    </Button>
                    <Button color="secondary" outline size="sm" onClick={onRefreshDiscordSetup}>
                      <i className="fas fa-sync-alt mr-2" />Refresh status
                    </Button>
                    {discordSetupConnected ? (
                      <Button color="secondary" outline size="sm" onClick={() => setDiscordSetupExpanded(!discordSetupExpanded)}>
                        <i className={`fas fa-chevron-${discordSetupExpanded ? "up" : "down"} mr-2`} />{discordSetupExpanded ? "Hide details" : "Show details"}
                      </Button>
                    ) : null}
                  </div>
                </div>
                <hr className="my-4" />
                <Form className="complex" autoComplete="off">
                  <h6 className="heading-small text-muted mb-4">
                    General Settings
                  </h6>
                  <div className="pl-lg-4">
                    <Row>
                      <Col lg="6">
                        <FormGroup>
                          <label
                            className="form-control-label"
                            htmlFor="input-client"
                          >
                            Chat Client
                          </label>
                          <div className="chat-client-row">
                            <Input id="input-client" value="Discord" disabled className="form-control" type="text" />
                            <span className="discord-status" role="status"
                              tabIndex={0}
                              title="Discord gateway connection status; this does not test slash commands."
                              aria-label={`Discord gateway: ${gatewayHealth ? gatewayHealth.state : "status unavailable"}. This does not test slash commands.`}>
                              <span aria-hidden="true" className={`discord-status-dot ${gatewayHealth?.state === "connected" ? "is-connected" : gatewayHealth?.state === "disconnected" ? "is-disconnected" : "is-pending"}`} />
                              <span>{gatewayHealth?.state === "connected" ? "Connected" : gatewayHealth?.state === "disconnected" ? "Unreachable" : gatewayHealth?.state === "recovering" ? "Reconnecting" : gatewayHealth ? "Connecting" : "Status unavailable"}</span>
                            </span>
                          </div>
                        </FormGroup>
                      </Col>
                    </Row>
                  </div>
                  <hr className="my-4" />
                  <div>
                    <h6 className="heading-small text-muted mb-4">
                      Discord Bot Settings
                    </h6>
                  </div>
                  <div className="pl-lg-4">
                    <Row>
                      <Col lg="6">
                        <FormGroup className={clientIdInvalid ? "has-danger" : clientIdChanged ? "has-success" : ""}>
                          <label
                            className="form-control-label"
                            htmlFor="input-client-id"
                          >
                            Application ID (Client ID)
                          </label>
                          <Input
                            value={clientId} onChange={onClientIdChange}
                            className="form-control-alternative"
                            id="input-client-id"
                            name="discord-application-id"
                            autoComplete="off"
                            data-lpignore="true"
                            data-1p-ignore="true"
                            data-bwignore="true"
                            placeholder="Paste the Discord application ID"
                            type="text"
                          />
                          {
                            clientIdInvalid ? (
                              <Alert className="mt-3" color="warning">
                                <strong>Client id is required.</strong>
                              </Alert>)
                              : null
                          }
                        </FormGroup>
                      </Col>
                      <Col lg="6">
                        <FormGroup className={botTokenInvalid ? "has-danger" : botTokenChanged ? "has-success" : ""}>
                          <label
                            className="form-control-label"
                            htmlFor="input-bot-token"
                          >
                            Bot Token
                          </label>
                          <Input
                            value={displayedBotToken} onChange={onBotTokenChange} onFocus={onBotTokenFocus}
                            className="form-control-alternative"
                            id="input-bot-token"
                            name="discord-bot-token"
                            autoComplete="new-password"
                            data-lpignore="true"
                            data-1p-ignore="true"
                            data-bwignore="true"
                            placeholder={botTokenConfigured ? "Saved token; leave blank to keep it" : "Paste the bot token"}
                            type="password"
                          />
                          {
                            botTokenInvalid ? (
                              <Alert className="mt-3" color="warning">
                                <strong>Bot token is required.</strong>
                              </Alert>)
                              : null
                          }
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col lg="6">
                        <FormGroup>
                          <MultiDropdown
                            name="Roles allowed to request TV shows"
                            create={true}
                            searchable={true}
                            placeholder={roleOptions.length > 0 ? "Select roles or enter role IDs. Leave blank for all roles." : "Connect the bot to browse roles, or enter role IDs."}
                            labelField="name"
                            valueField="id"
                            dropdownHandle={false}
                            selectedItems={getSelectedOptions(tvShowRoles, roleOptions)}
                            items={roleOptions}
                            onChange={newTvShowRoles => setTvShowRoles(newTvShowRoles.filter(x => /\S/.test(x.id)).map(x => x.id.trim()))} />
                        </FormGroup>
                      </Col>
                      <Col lg="6">
                        <FormGroup>
                          <MultiDropdown
                            name="Roles allowed to request movies"
                            create={true}
                            searchable={true}
                            placeholder={roleOptions.length > 0 ? "Select roles or enter role IDs. Leave blank for all roles." : "Connect the bot to browse roles, or enter role IDs."}
                            labelField="name"
                            valueField="id"
                            dropdownHandle={false}
                            selectedItems={getSelectedOptions(movieRoles, roleOptions)}
                            items={roleOptions}
                            onChange={newMovieRoles => setMovieRoles(newMovieRoles.filter(x => /\S/.test(x.id)).map(x => x.id.trim()))} />
                        </FormGroup>
                      </Col>
                      <Col lg="6">
                        <FormGroup>
                          <MultiDropdown
                            name="Roles allowed to request music"
                            create={true}
                            searchable={true}
                            placeholder={roleOptions.length > 0 ? "Select roles or enter role IDs. Leave blank for all roles." : "Connect the bot to browse roles, or enter role IDs."}
                            labelField="name"
                            valueField="id"
                            dropdownHandle={false}
                            selectedItems={getSelectedOptions(musicRoles, roleOptions)}
                            items={roleOptions}
                            onChange={newMusicRoles => setMusicRoles(newMusicRoles.filter(x => /\S/.test(x.id)).map(x => x.id.trim()))} />
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col md="12">
                        <FormGroup>
                          <MultiDropdown
                            name="Channel(s) to monitor requests"
                            create={true}
                            searchable={true}
                            placeholder={channelOptions.length > 0 ? "Select channels or enter channel IDs. Leave blank for all channels." : "Connect the bot to browse channels, or enter channel IDs."}
                            labelField="name"
                            valueField="id"
                            dropdownHandle={false}
                            selectedItems={getSelectedOptions(monitoredChannels, channelOptions)}
                            items={channelOptions}
                            onChange={newMonitoredChannels => setMonitoredChannels(newMonitoredChannels.filter(x => /\S/.test(x.id)).map(x => x.id.trim().replace(/^#/, '')))} />
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col lg="6">
                        <FormGroup>
                          <label
                            className="form-control-label"
                            htmlFor="input-status-message"
                          >
                            Status Message
                          </label>
                          <Input
                            value={statusMessage} onChange={onStatusMessageChange}
                            className="form-control-alternative"
                            id="input-status-message"
                            placeholder="Enter status message (Optional)"
                            type="text"
                          />
                        </FormGroup>
                      </Col>
                    </Row>
                  </div>
                  <div>
                    <h6 className="heading-small text-muted mt-4">
                      Discord Notification Settings
                    </h6>
                  </div>
                  <div className="pl-lg-4">
                    <Row>
                      <Col lg="6">
                        <Dropdown
                          name="Notifications"
                          value={notificationMode}
                          items={[{ name: "Disabled", value: "Disabled" }, { name: "Via private messages", value: "PrivateMessages" }, { name: "Via channel(s)", value: "Channels" }]}
                          onChange={newNotificationMode => setNotificationMode(newNotificationMode)} />
                      </Col>
                      <Col lg="6">
                        {
                          notificationMode === "Channels"
                            ? <>
                              <FormGroup>
                                <MultiDropdown
                                  name="Channel(s) to send notifications to"
                                  create={true}
                                  searchable={true}
                                  placeholder={channelOptions.length > 0 ? "Select channels or enter channel IDs." : "Connect the bot to browse channels, or enter channel IDs."}
                                  labelField="name"
                                  valueField="id"
                                  dropdownHandle={false}
                                  selectedItems={getSelectedOptions(notificationChannels, channelOptions)}
                                  items={channelOptions}
                                  onChange={newNotificationChannels => setNotificationChannels(newNotificationChannels.filter(x => /\S/.test(x.id)).map(x => x.id.trim().replace(/^#/, '')))} />
                              </FormGroup>
                            </>
                            : null
                        }
                      </Col>
                    </Row>
                    {
                      notificationMode !== "Disabled"
                        ? <>
                          <Row>
                            <Col md="12">
                              <FormGroup className="custom-control custom-control-alternative custom-checkbox mb-3">
                                <Input
                                  className="custom-control-input"
                                  id="automaticRequests"
                                  type="checkbox"
                                  onChange={e => { setAutomaticallyNotifyRequesters(!automaticallyNotifyRequesters); }}
                                  checked={automaticallyNotifyRequesters}
                                />
                                <label
                                  className="custom-control-label"
                                  htmlFor="automaticRequests"
                                >
                                  <span className="text-muted">Automatically notify users of downloaded content when they make requests</span>
                                </label>
                              </FormGroup>
                            </Col>
                          </Row>
                        </>
                        : null
                    }
                  </div>
                  <div>
                    <h6 className="heading-small text-muted mt-4">
                      Discord Miscellaneous Settings
                    </h6>
                  </div>
                  <div className="pl-lg-4">
                    <Row>
                      <Col md="12">
                        <FormGroup className="custom-control custom-control-alternative custom-checkbox mb-3">
                          <Input
                            className="custom-control-input"
                            id="enableRequestDM"
                            type="checkbox"
                            onChange={e => { setEnableRequestsThroughDirectMessages(!enableRequestsThroughDirectMessages); }}
                            checked={enableRequestsThroughDirectMessages}
                          />
                          <label
                            className="custom-control-label"
                            htmlFor="enableRequestDM"
                          >
                            <span className="text-muted">Enable requesting via a private message, all role restrictions will be ignored, even on the servers.<br /><strong>(It might take up to an hour for the commands to show up on your servers.)</strong></span>
                          </label>
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col md="12">
                        <FormGroup className="custom-control custom-control-alternative custom-checkbox mb-3">
                          <Input
                            className="custom-control-input"
                            id="deleteRequestMessages"
                            type="checkbox"
                            onChange={e => { setAutomaticallyPurgeCommandMessages(!automaticallyPurgeCommandMessages); }}
                            checked={automaticallyPurgeCommandMessages}
                          />
                          <label
                            className="custom-control-label"
                            htmlFor="deleteRequestMessages"
                          >
                            <span className="text-muted">Hide slash command request messages in channels.</span>
                          </label>
                        </FormGroup>
                      </Col>
                    </Row>
                    <Row>
                      <Col md="12">
                      </Col>
                    </Row>
                  </div>
                  <div className="pl-lg-4">
                    <div className="mt-4">
                      {
                        testSettingsRequested && !isTestingSettings ?
                          !testSettingsSuccess ? (
                            <Alert className="text-center" color="danger">
                              <strong>{testSettingsError}.</strong>
                            </Alert>)
                            : <Alert className="text-center" color="success">
                              <strong>The specified settings are valid.</strong>
                            </Alert>
                          : null
                      }
                    </div>
                    <Row>
                      <Col>
                        <FormGroup className="text-right">
                          <button onClick={onTestSettings} disabled={!validateBotToken()} className="btn mt-3 btn-icon btn-3 btn-default" type="button">
                            <span className="btn-inner--icon">
                              {
                                isTestingSettings ? (
                                  <Oval
                                    wrapperClass="loader"
                                    type="Oval"
                                    color="#11cdef"
                                    height={19}
                                    width={19}
                                  />)
                                  : (<i className="fas fa-cogs"></i>)
                              }</span>
                            <span className="btn-inner--text">Test Settings</span>
                          </button>
                          <button onClick={onOpenInvite} disabled={!inviteUrl || !validateClientId()} className="btn mt-3 btn-icon btn-3 btn-info" type="button">
                            <span className="btn-inner--icon"><i className="fas fa-external-link-alt"></i></span>
                            <span className="btn-inner--text">Open Discord Invite</span>
                          </button>
                        </FormGroup>
                      </Col>
                    </Row>
                  </div>
                  <hr className="my-4" />
                  <h6 className="heading-small text-muted mb-4">
                    Chat Command Options
                  </h6>
                  <div className="pl-lg-4">
                    <Row>
                      <Col lg="6">
                        <Dropdown
                          name="Language"
                          value={language}
                          items={availableLanguages.map(x => { return { name: x, value: x } })}
                          onChange={newLanguage => setLanguage(newLanguage)} />
                      </Col>
                    </Row>
                    <Row>
                      <Col>
                        <FormGroup className="mt-4">
                          {
                            saveAttempted && !isSaving ?
                              !saveSuccess ? (
                                <Alert className="text-center" color="danger">
                                  <strong>{saveError}</strong>
                                </Alert>)
                                : <Alert className="text-center" color="success">
                                  <strong>Settings updated successfully.</strong>
                                </Alert>
                              : null
                          }
                        </FormGroup>
                        <FormGroup className="text-right">
                          <button className="btn btn-icon btn-3 btn-primary" onClick={onSaving} disabled={isSaving} type="button">
                            <span className="btn-inner--icon"><i className="fas fa-save"></i></span>
                            <span className="btn-inner--text">Save Changes</span>
                          </button>
                        </FormGroup>
                      </Col>
                    </Row>
                  </div>
                </Form>
              </CardBody>
            </Card>
          </Col>
        </Row>
      </Container>
      <Modal isOpen={guidedSetupOpen} toggle={() => setGuidedSetupOpen(false)} size="lg" centered>
        <ModalHeader toggle={() => setGuidedSetupOpen(false)}>
          Guided Discord setup
        </ModalHeader>
        <ModalBody>
          <div className="guided-setup-steps">
            {[1, 2, 3, 4, 5].map(step => (
              <div key={step} className={`guided-setup-step ${guidedSetupStep === step ? "is-current" : guidedSetupStep > step ? "is-complete" : ""}`}>
                <span>{step}</span>
                <small>{["Application", "Bot token", "Save", "Invite", "Verify"][step - 1]}</small>
              </div>
            ))}
          </div>
          <h3 className="mt-4">Step {guidedSetupStep}: {guidedStepTitle}</h3>

          {guidedSetupStep === 1 ? (
            <div className="guided-setup-content">
              <p>First create the Discord application that will own your Requestrr bot.</p>
              <ol>
                <li>Click <strong>Open Developer Portal</strong> below.</li>
                <li>Click <strong>New Application</strong>, enter a name, and click <strong>Create</strong>.</li>
                <li>Open <strong>General Information</strong> and copy the <strong>Application ID</strong>.</li>
                <li>Paste the ID below, then click <strong>Next</strong>.</li>
              </ol>
              <Button color="secondary" outline onClick={openDiscordDeveloperPortal}>
                <i className="fas fa-external-link-alt mr-2" />Open Developer Portal
              </Button>
              <FormGroup className="mt-4">
                <label className="form-control-label" htmlFor="guided-client-id">Application ID (Client ID)</label>
                <Input id="guided-client-id" name="guided-discord-application-id" value={clientId} onChange={onClientIdChange} autoComplete="off" data-lpignore="true" data-1p-ignore="true" data-bwignore="true" placeholder="Paste the Application ID here" />
              </FormGroup>
            </div>
          ) : null}

          {guidedSetupStep === 2 ? (
            <div className="guided-setup-content">
              <p>Now create the bot user and copy its private token.</p>
              <ol>
                <li>Open the <strong>Bot</strong> page for your application.</li>
                <li>If Discord asks, click <strong>Add Bot</strong> and confirm.</li>
                <li>Click <strong>Reset Token</strong>, confirm, then click <strong>Copy</strong>.</li>
                <li>Paste the token below. It is never shown again after it is saved.</li>
              </ol>
              <div className="guided-setup-permissions">
                <strong>Permissions used when the bot is invited</strong>
                <p className="mb-2">The generated invite requests:</p>
                <ul>
                  <li>Send Messages</li>
                  <li>Send TTS Messages</li>
                  <li>Manage Messages</li>
                  <li>Embed Links</li>
                  <li>Attach Files</li>
                  <li>Read Message History</li>
                  <li>Mention Everyone</li>
                  <li>Use External Emojis</li>
                  <li>Add Reactions</li>
                </ul>
                <small>No Administrator permission or privileged gateway intents are required. The channels used by Requestrr must also allow the bot to view them.</small>
              </div>
              <div className="guided-setup-actions">
                <Button color="secondary" outline onClick={openDiscordBotSettings} disabled={!clientId}>
                  <i className="fas fa-external-link-alt mr-2" />Open Bot Settings
                </Button>
              </div>
              <FormGroup className="mt-4">
                <label className="form-control-label" htmlFor="guided-bot-token">Bot Token</label>
                <Input id="guided-bot-token" name="guided-discord-bot-token" value={displayedBotToken} onChange={onBotTokenChange} onFocus={onBotTokenFocus} type="password" autoComplete="new-password" data-lpignore="true" data-1p-ignore="true" data-bwignore="true" placeholder={botTokenConfigured ? "Saved token; click to replace it" : "Paste the token here"} />
              </FormGroup>
              {testSettingsRequested && !testSettingsSuccess ? <Alert color="danger">{testSettingsError}</Alert> : null}
              {testSettingsRequested && testSettingsSuccess ? <Alert color="success">Token accepted{discordSetup?.bot?.username ? ` for ${discordSetup.bot.username}` : ""}.</Alert> : null}
            </div>
          ) : null}

          {guidedSetupStep === 3 ? (
            <div className="guided-setup-content">
              <p>Requestrr now has the details it needs. Save them so the bot can connect and discover your Discord servers.</p>
              <div className="guided-setup-summary">
                <div><strong>Application ID:</strong> {clientId}</div>
                <div><strong>Bot token:</strong> {botTokenConfigured ? "Saved" : "Ready to save"}</div>
              </div>
              <Button color="primary" onClick={handleGuidedSave} disabled={isSaving || !validateClientId() || !validateBotToken()}>
                {isSaving ? "Saving…" : "Save bot details and continue"}
              </Button>
              {saveAttempted && !saveSuccess ? <Alert className="mt-3" color="danger">{saveError}</Alert> : null}
            </div>
          ) : null}

          {guidedSetupStep === 4 ? (
            <div className="guided-setup-content">
              <p>Install the bot into the Discord server where people will make requests.</p>
              <ol>
                <li>Click <strong>Open Discord Invite</strong>.</li>
                <li>Select your server from the dropdown.</li>
                <li>Click <strong>Continue</strong>, review the permissions, then click <strong>Authorize</strong>.</li>
                <li>Complete Discord’s verification if it appears.</li>
                <li>Return here and click <strong>I invited the bot</strong>.</li>
              </ol>
              <div className="guided-setup-actions">
                <Button color="primary" onClick={handleGuidedInvite} disabled={!inviteUrl || !validateClientId()}>
                  <i className="fas fa-external-link-alt mr-2" />Open Discord Invite
                </Button>
                <Button color="success" outline onClick={() => setGuidedSetupStep(5)}>
                  I invited the bot
                </Button>
              </div>
            </div>
          ) : null}

          {guidedSetupStep === 5 ? (
            <div className="guided-setup-content">
              <p>Requestrr is checking the bot connection. Leave this window open while Discord finishes the installation.</p>
              <div className="guided-setup-verification">
                <div className={setupChecks.connected ? "is-complete" : ""}>● Gateway connection {setupChecks.connected ? "ready" : "waiting"}</div>
                <div className={setupChecks.serverFound ? "is-complete" : ""}>● Server membership {setupChecks.serverFound ? "detected" : "waiting for invitation"}</div>
                <div className={setupChecks.canSendMessages ? "is-complete" : ""}>● Message permissions {setupChecks.canSendMessages ? "ready" : "not confirmed"}</div>
                <div className={setupChecks.canUseApplicationCommands ? "is-complete" : ""}>● Slash command permissions {setupChecks.canUseApplicationCommands ? "ready" : "not confirmed"}</div>
              </div>
              {setupGuilds.length > 0 ? <p className="text-muted">Detected server(s): {setupGuilds.map(guild => guild.name).join(", ")}</p> : null}
              <Button color="info" outline onClick={onRefreshDiscordSetup}>
                <i className="fas fa-sync-alt mr-2" />Refresh verification
              </Button>
            </div>
          ) : null}
        </ModalBody>
        <ModalFooter>
          {guidedSetupStep > 1 ? <Button color="secondary" outline onClick={() => setGuidedSetupStep(guidedSetupStep - 1)}>Back</Button> : null}
          {guidedSetupStep === 1 ? <Button color="primary" onClick={() => setGuidedSetupStep(2)} disabled={!validateClientId()}>Next</Button> : null}
          {guidedSetupStep === 2 ? <Button color="primary" onClick={handleGuidedTest} disabled={isTestingSettings || !validateBotToken()}>{isTestingSettings ? "Testing…" : "Test token and continue"}</Button> : null}
          {guidedSetupStep === 5 ? <Button color="success" onClick={() => setGuidedSetupOpen(false)} disabled={!setupChecks.connected || !setupChecks.serverFound}>Finish setup</Button> : null}
          <Button color="link" onClick={() => setGuidedSetupOpen(false)}>Set up later</Button>
        </ModalFooter>
      </Modal>
    </>
  );
}

export default ChatClients;
