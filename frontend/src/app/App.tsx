import { BrowserRouter, Routes, Route } from "react-router-dom";
import HomePage from "../features/home/HomePage";
import ConceptPage from "../features/design/ConceptPage";
import BuildingPermitChat from "../features/building-permit-chat/BuildingPermitChat";

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<HomePage />} />
        <Route path="/concept" element={<ConceptPage />} />
      </Routes>
      <BuildingPermitChat />
    </BrowserRouter>
  );
}
