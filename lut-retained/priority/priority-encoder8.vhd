-- Ejerce: codificador de prioridad 8 a 3 con bit de valido, escrito como cadena if/elsif desde el bit mas significativo.
library ieee;
use ieee.std_logic_1164.all;

entity pr_encoder8 is
  port (
    req   : in  std_logic_vector(7 downto 0);
    code  : out std_logic_vector(2 downto 0);
    valid : out std_logic
  );
end entity pr_encoder8;

architecture rtl of pr_encoder8 is
begin
  process (all)
  begin
    valid <= '1';
    if req(7) = '1' then
      code <= "111";
    elsif req(6) = '1' then
      code <= "110";
    elsif req(5) = '1' then
      code <= "101";
    elsif req(4) = '1' then
      code <= "100";
    elsif req(3) = '1' then
      code <= "011";
    elsif req(2) = '1' then
      code <= "010";
    elsif req(1) = '1' then
      code <= "001";
    elsif req(0) = '1' then
      code <= "000";
    else
      code  <= "000";
      valid <= '0';
    end if;
  end process;
end architecture rtl;
